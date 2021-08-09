using AudioBand.AudioSource;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;
using WindowsAudioSource.Extensions;
using WindowsAudioSource.Wrappers;

namespace WindowsAudioSource
{
    public class WindowsAudioSource : IAudioSource
    {
        #region Brainstorming TODOs
        // TODO: Add setting for "smooth" track progress, since updates don't seem to come in each second
        //       -> Maybe. Need to test how well this would work
        // TODO: Add setting for "forcing" stricter synchronization between the current session and playback/timeline/media properties changes, as media properties (especially album art) sometimes get out of sync
        //       -> Maybe. Depends on the complexity and if it's worth the potential tradeoffs.
        //          Primarily an issue when *very* quickly switching between multiple audio streams from the same app.
        //          Could either fire all playback/timeline/media properties changed events when any of them fire, or just use the current session rather than the sender?
        #endregion Brainstorming TODOs

        #region Constants
        private static readonly GlobalSystemMediaTransportControlsSessionPlaybackStatus[] SupportedPlaybackStatusesInPriorityOrder =
            new GlobalSystemMediaTransportControlsSessionPlaybackStatus[]
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped
            };
        #endregion Constants

        #region Settings
        // NOTE: It appears that the settings in the UI are placed in lexical order based on the property names. 
        // AudioSourceSetting.Priority has no part in the setting display order, only the order in which
        // simultaneous setting changes are applied.

        [AudioSourceSetting(SettingConstants.CurrentSessionCapabilitiesName,
            Description = SettingConstants.CurrentSessionCapabilitiesDescription,
            Options = SettingOptions.ReadOnly)]
        public string CurrentSessionCapabilities
        {
            get
            {
                lock (_currentSessionCapabilitiesMutex)
                {
                    return _currentSourceCapabilities;
                }
            }

            set
            {
                lock (_currentSessionCapabilitiesMutex)
                {
                    if (value == _currentSourceCapabilities)
                    {
                        return;
                    }

                    _currentSourceCapabilities = value;
                }

                LogEventInvocationIfFailed(SettingChanged, this, new SettingChangedEventArgs(SettingConstants.CurrentSessionCapabilitiesName));
            }
        }

        [AudioSourceSetting(SettingConstants.CurrentSessionSourceName,
            Description = SettingConstants.CurrentSessionSourceDescription,
            Options = SettingOptions.ReadOnly)]
        public string CurrentSessionSource
        {
            get
            {
                lock (_currentSessionSourceMutex)
                {
                    return _currentSourceAppUserModelId;
                }
            }

            set
            {
                lock (_currentSessionSourceMutex)
                {
                    if (value == _currentSourceAppUserModelId)
                    {
                        return;
                    }

                    _currentSourceAppUserModelId = value;
                }

                LogEventInvocationIfFailed(SettingChanged, this, new SettingChangedEventArgs(SettingConstants.CurrentSessionSourceName));
            }
        }

        [AudioSourceSetting(SettingConstants.CurrentSessionTypeName,
            Description = SettingConstants.CurrentSessionTypeDescription,
            Options = SettingOptions.ReadOnly)]
        public string CurrentSessionType
        {
            get
            {
                lock (_currentSessionTypeMutex)
                {
                    return _currentSourceType;
                }
            }

            set
            {
                lock (_currentSessionTypeMutex)
                {
                    if (value == _currentSourceType)
                    {
                        return;
                    }

                    _currentSourceType = value;
                }

                LogEventInvocationIfFailed(SettingChanged, this, new SettingChangedEventArgs(SettingConstants.CurrentSessionTypeName));
            }
        }

        [AudioSourceSetting(SettingConstants.MusicSessionsOnlyName,
            Description = SettingConstants.MusicSessionsOnlyDescription,
            Priority = 9)]
        public bool MusicSessionsOnly
        {
            get
            {
                lock (_musicSessionsOnlyMutex)
                {
                    return _musicSessionsOnly;
                }
            }

            set
            {
                bool newMusicSessionsOnlyValue;
                lock (_musicSessionsOnlyMutex)
                {
                    if (value == _musicSessionsOnly)
                    {
                        return;
                    }

                    _musicSessionsOnly = value;
                    newMusicSessionsOnlyValue = _musicSessionsOnly;
                }

                _logger.Debug($"MusicSessionsOnly Setting Changed: {value}");
                OnMusicSessionsOnlySettingChanged(newMusicSessionsOnlyValue);
            }
        }

        [AudioSourceSetting(SettingConstants.SessionSourceDisallowListName,
            Description = SettingConstants.SessionSourceDisallowListDescription,
            Priority = 10)]
        public string SessionSourceDisallowList
        {
            get
            {
                lock (_sessionSourceDisallowListMutex)
                {
                    return _disallowedAppUserModelIdsDisplayText;
                }
            }

            set
            {
                IList<string> newDisallowedAppUserModelIdsValue;
                string newDisallowedAppUserModelIdsDisplayText;
                bool listValueDidChange = false;
                bool displayTextDidChange = false;
                lock (_sessionSourceDisallowListMutex)
                {
                    if (value == _disallowedAppUserModelIdsDisplayText)
                    {
                        return;
                    }

                    // Convert into a list and remove all empty values
                    newDisallowedAppUserModelIdsValue = value.Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();

                    // Combine back into a string to potentially update the settings UI with all empty values removed
                    newDisallowedAppUserModelIdsDisplayText = string.Join(",", newDisallowedAppUserModelIdsValue);

                    if (!_disallowedAppUserModelIds.SequenceEqual(newDisallowedAppUserModelIdsValue))
                    {
                        _disallowedAppUserModelIds = newDisallowedAppUserModelIdsValue;
                        listValueDidChange = true;
                    }

                    _disallowedAppUserModelIdsDisplayText = newDisallowedAppUserModelIdsDisplayText;
                    displayTextDidChange = value != newDisallowedAppUserModelIdsDisplayText;
                }

                // If the disallow list changed then ensure our current session is valid
                if (listValueDidChange)
                {
                    _logger.Debug($"SessionSourceDisallowList Changed: '{newDisallowedAppUserModelIdsDisplayText}'");
                    OnSessionSourceDisallowListSettingChanged(newDisallowedAppUserModelIdsValue);
                }

                // If the raw text value of the setting changed then update the settings UI
                if (displayTextDidChange)
                {
                    LogEventInvocationIfFailed(SettingChanged, this, new SettingChangedEventArgs(SettingConstants.SessionSourceDisallowListName));
                }
            }
        }
        #endregion Settings

        #region Public Properties
        public string Name => IsWindowsVersionSupported ? "Windows" : "Windows (Not Supported)";

        public IAudioSourceLogger Logger { get; set; }
        #endregion Public Properties

        #region Events
        public event EventHandler<SettingChangedEventArgs> SettingChanged;
        public event EventHandler<TrackInfoChangedEventArgs> TrackInfoChanged;
        public event EventHandler<bool> IsPlayingChanged;
        public event EventHandler<TimeSpan> TrackProgressChanged;
        public event EventHandler<float> VolumeChanged;
        public event EventHandler<bool> ShuffleChanged;
        public event EventHandler<RepeatMode> RepeatModeChanged;
        #endregion Events

        #region Private Properties
        private bool IsWindowsVersionSupported => _apiInformationProvider.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 7);
        #endregion Private Properties

        #region Instance Variables
        private readonly IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory _windowsAudioSessionManagerFactory;
        private readonly IApiInformationProvider _apiInformationProvider;
        private readonly SessionLogger _logger;

        private IGlobalSystemMediaTransportControlsSessionManagerWrapper _sessionManager;
        private IGlobalSystemMediaTransportControlsSessionWrapper _currentSession;

        // State
        private bool _isPlaying;
        private TimeSpan _trackProgress;
        private bool _shuffle;
        private RepeatMode _repeatMode;
        private Image _albumArt;
        private bool _isPlaybackPositionEnabled;

        // Settings
        private string _currentSourceAppUserModelId = string.Empty;
        private string _currentSourceType = string.Empty;
        private IList<string> _disallowedAppUserModelIds = new List<string>();
        private string _disallowedAppUserModelIdsDisplayText = string.Empty;
        private string _currentSourceCapabilities = string.Empty;
        private bool _musicSessionsOnly = false;

        // Synchronization
        private readonly object _sessionManagerMutex = new object();
        private readonly object _currentSessionMutex = new object();

        private readonly object _isPlayingMutex = new object();
        private readonly object _trackProgressMutex = new object();
        private readonly object _shuffleMutex = new object();
        private readonly object _repeatModeMutex = new object();
        private readonly object _isPlaybackProgressEnabledMutex = new object();
        private readonly SemaphoreSlim _mediaPropertiesSemaphore = new SemaphoreSlim(1, 1); // Semaphore needed for this since the critical section it protects makes async calls

        private readonly object _currentSessionSourceMutex = new object();
        private readonly object _sessionSourceDisallowListMutex = new object();
        private readonly object _currentSessionTypeMutex = new object();
        private readonly object _musicSessionsOnlyMutex = new object();
        private readonly object _currentSessionCapabilitiesMutex = new object();
        #endregion Instance Variables

        #region Constructors
        public WindowsAudioSource()
            : this(new GlobalSystemMediaTransportControlsSessionManagerWrapperFactory(), new ApiInformationProvider())
        {
        }

        public WindowsAudioSource(IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory windowsAudioSessionManagerFactory, IApiInformationProvider apiInformationProvider)
        {
            _windowsAudioSessionManagerFactory = windowsAudioSessionManagerFactory ?? throw new ArgumentNullException(nameof(windowsAudioSessionManagerFactory));
            _apiInformationProvider = apiInformationProvider ?? throw new ArgumentNullException(nameof(apiInformationProvider));

            // Intentionally not locking around current session here as it would cause too much contention due to the lock being aquired for every log call
            // This is only for log attribution, so it's not an issue if it's not always 100% accurate
            _logger = new SessionLogger(() => Logger, () => _currentSession?.SourceAppUserModelId);
        }
        #endregion Constructors

        #region Activation
        public async Task ActivateAsync()
        {
            if (!IsWindowsVersionSupported)
            {
                _logger.Warn("Windows audio source is only supported on Windows 10 version 1809 and later");
                return;
            }

            var sessionManager = await _windowsAudioSessionManagerFactory.GetInstanceAsync();
            await SetSessionManagerAsync(sessionManager);
        }

        public async Task DeactivateAsync()
        {
            await SetSessionManagerAsync(null);
        }
        #endregion Activation

        #region Controls
        public Task NextTrackAsync() =>
            LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TrySkipNextAsync().AsTask();
                    }
                });

        public Task PauseTrackAsync() =>
            LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TryPauseAsync().AsTask();
                    }
                });

        public Task PlayTrackAsync() =>
                LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TryPlayAsync().AsTask();
                    }
                });

        public Task PreviousTrackAsync() =>
            LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TrySkipPreviousAsync().AsTask();
                    }
                });

        public Task SetPlaybackProgressAsync(TimeSpan newProgress)
        {
            // Try to get state values from the current session to perform some sanity checks before actually
            // attempting to change the position.
            bool isPlaybackPositionDisabled;
            TimeSpan? trackEndTime;
            TimeSpan? trackPosition;
            lock (_currentSessionMutex)
            {
                isPlaybackPositionDisabled = _currentSession?.GetPlaybackInfo()?.Controls.IsPlaybackPositionEnabled == false;
                var timelineProperties = _currentSession?.GetTimelineProperties();
                trackEndTime = timelineProperties?.EndTime;
                trackPosition = timelineProperties?.Position;
            }

            // Some apps don't support changing the playback postition, so we need to handle this by preventing
            // the progress change from the user.
            // Technically this shouldn't be possible since we also do not set the track end time when changing
            // changing the playback position isn't possible, but this having this safety net doesn't hurt.
            if (isPlaybackPositionDisabled)
            {
                _logger.Warn("Ignoring set playback progress command: Current session does not support setting playback position");

                // Revert UI progress change from the user
                LogEventInvocationIfFailed(TrackProgressChanged, this, TimeSpan.Zero);
                return Task.CompletedTask;
            }

            // The TryChangePlaybackPositionAsync method doesn't seem to prevent setting the position
            // to invalid values (such as less than zero or greater than the track length), so we need to
            // account for that ourselves by preventing any such progress changes (even though they
            // shouldn't be possible).
            if (trackEndTime.HasValue && (newProgress < TimeSpan.Zero || newProgress > trackEndTime.Value))
            {
                _logger.Warn($"Ignoring set playback progress command: New progress is outside the valid range for this track. NewProgress={newProgress}; TrackEndTime={(trackEndTime.HasValue ? trackEndTime.Value.ToString() : "null")}");

                // If for some reason we weren't able to get the tack position we can't forcibly revert
                // the UI change from the user, but the next TrackProgress changed event from the app
                // should sort that out within a few seconds.
                if (trackPosition.HasValue)
                {
                    // Revert UI progress change from the user back to the current position
                    LogEventInvocationIfFailed(TrackProgressChanged, this, trackPosition.Value);
                }

                return Task.CompletedTask;
            }

            return LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        // This needs to be in ticks, per discussion here:
                        // https://github.com/MicrosoftDocs/winrt-api/issues/1725
                        return _currentSession.TryChangePlaybackPositionAsync(newProgress.Ticks).AsTask();
                    }
                });
        }

        public Task SetRepeatModeAsync(RepeatMode newRepeatMode) =>
            LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TryChangeAutoRepeatModeAsync(newRepeatMode.ToMediaPlaybackAutoRepeatMode()).AsTask();
                    }
                });

        public Task SetShuffleAsync(bool shuffleOn) =>
            LogPlayerCommandIfFailed(() =>
                {
                    lock (_currentSessionMutex)
                    {
                        if (_currentSession == null)
                        {
                            return Task.FromResult(false);
                        }

                        return _currentSession.TryChangeShuffleActiveAsync(shuffleOn).AsTask();
                    }
                });

        public Task SetVolumeAsync(float newVolume)
        {
            _logger.Error("Volume Not Supported!");
            return Task.CompletedTask;
        }
        #endregion Controls

        #region Session Management
        private async Task SetSessionManagerAsync(IGlobalSystemMediaTransportControlsSessionManagerWrapper newSessionManager)
        {
            lock (_sessionManagerMutex)
            {
                if (Equals(newSessionManager, _sessionManager))
                {
                    _logger.Debug($"Ignoring new session manager: New session manager is already the current session manager. (IsNull={newSessionManager == null})");
                    return;
                }

                // Unregister event handlers from the old session manager
                if (_sessionManager != null)
                {
                    _sessionManager.CurrentSessionChanged -= OnCurrentSessionChanged;
                    _sessionManager.SessionsChanged -= OnSessionsChanged;
                }

                // Swap the session managers
                _sessionManager = newSessionManager;

                // Register event handlers on the new current session manager
                if (_sessionManager != null)
                {
                    _sessionManager.CurrentSessionChanged += OnCurrentSessionChanged;
                    _sessionManager.SessionsChanged += OnSessionsChanged;
                }
            }

            if (newSessionManager != null)
            {
                // Get the current session from the new session manager, and check if it's allowed based on user settings
                var currentSession = newSessionManager.GetCurrentSession();
                if (IsSessionAllowed(currentSession, out var disallowMessage))
                {
                    await SetCurrentSessionAsync(currentSession);
                }
                else
                {
                    _logger.Debug($"Current session from new session manager is disallowed: {disallowMessage}");
                    await OnSessionsChangedAsync(newSessionManager, null);
                }
            }
            else
            {
                await SetCurrentSessionAsync(null);
            }
        }

        private async Task SetCurrentSessionAsync(IGlobalSystemMediaTransportControlsSessionWrapper newCurrentSession)
        {
            // Check whether the new session has been disallowed by the user
            if (!IsSessionAllowed(newCurrentSession, out var disallowMessage))
            {
                _logger.Info($"Ignoring current session changed event: {disallowMessage}");
                return;
            }

            lock (_currentSessionMutex)
            {
                if (Equals(newCurrentSession, _currentSession))
                {
                    _logger.Debug($"Ignoring current session changed event: New session is already the current session. (IsNull={newCurrentSession == null})");
                    return;
                }

                // Unregister event handlers from the old session
                if (_currentSession != null)
                {
                    _currentSession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                    _currentSession.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
                    _currentSession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                }

                // Swap the sessions
                _currentSession = newCurrentSession;

                // Register event handlers on the new current session
                if (_currentSession != null)
                {
                    _currentSession.PlaybackInfoChanged += OnPlaybackInfoChanged;
                    _currentSession.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
                    _currentSession.MediaPropertiesChanged += OnMediaPropertiesChanged;
                }
            }

            // Setup the new session
            CurrentSessionSource = newCurrentSession?.SourceAppUserModelId ?? string.Empty;
            if (newCurrentSession != null)
            {
                // Update everything for the new session
                await OnPlaybackInfoChangedAsync(newCurrentSession, null, updatingSession: true);
                OnTimelinePropertiesChanged(newCurrentSession, null);
                await OnMediaPropertiesChangedAsync(newCurrentSession, null);

                LogSessionCapabilities(newCurrentSession);
            }
            else
            {
                _logger.Debug("New session is null, resetting media info and playback state");

                // If there is no new session, reset everything
                await ResetPlaybackInfoAsync();
                ResetTrackInfo();
                ResetTrackProgress();
            }
        }
        #endregion Session Management

        #region Session Manager Event Handler Delegates
        private async void OnCurrentSessionChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, CurrentSessionChangedEventArgs args)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring current session changed event: Sender is null");
                return;
            }

            await SetCurrentSessionAsync(sender.GetCurrentSession());
        }

        private async void OnSessionsChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, SessionsChangedEventArgs args)
        {
            await OnSessionsChangedAsync(sender, args);
        }

        private async Task OnSessionsChangedAsync(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, SessionsChangedEventArgs args)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring session changed event: Sender is null");
                return;
            }

            string disallowMessage;
            lock (_currentSessionMutex)
            {
                // Only try selecting a better session if the user has settings that restrict the current session
                if (_currentSession == null)
                {
                    // If the current session is null and any session restriction settings are enabled, then we should try searching for a better session
                    if (AreCurrentSessionRestrictionSettingsEnabled(out var restrictionSettingsMessage))
                    {
                        disallowMessage = $"Current session is null settings restricting the current session are enabled: {restrictionSettingsMessage}";
                    }
                    else
                    {
                        // If no session restriction settings are enabled then the current sesion being null is entirely valid
                        _logger.Debug("Ignoring sessions changed event: Current session is null and no settings restricting the current session are enabled");
                        return;
                    }
                }
                else if (IsSessionAllowed(_currentSession, out disallowMessage))
                {
                    // If the current session is not null and is not restricted based on user settings, then it's valid
                    _logger.Debug("Ignoring sessions changed event: Current session is still allowed based on user settings");
                    return;
                }
            }

            _logger.Debug($"Checking for better session based on user settings: {disallowMessage}");

            // Try to find another session that might be one the user wants
            // If no valid session is found, we'll just assume nothing is playing and reset everything
            var currentSessions = sender.GetSessions();
            var newSession = GetNextBestSession(currentSessions);
            if (newSession == null)
            {
                _logger.Debug("No valid session found");
            }
            else
            {
                var newPlaybackInfo = newSession.GetPlaybackInfo();
                _logger.Debug($"Better session candidate found: NewPlaybackType='{newPlaybackInfo.PlaybackType}'; NewPlaybackStatus='{newPlaybackInfo.PlaybackStatus}'; NewAppId='{newSession.SourceAppUserModelId}'");
            }

            await SetCurrentSessionAsync(newSession);
        }
        #endregion Session Manager Event Handler Delegates

        #region Session Event Handler Delegates
        private async void OnPlaybackInfoChanged(IGlobalSystemMediaTransportControlsSessionWrapper sender, PlaybackInfoChangedEventArgs args)
        {
            await OnPlaybackInfoChangedAsync(sender, args);
        }

        private async Task OnPlaybackInfoChangedAsync(IGlobalSystemMediaTransportControlsSessionWrapper sender, PlaybackInfoChangedEventArgs args, bool updatingSession = false)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring playback info changed event: Sender is null");
                return;
            }

            lock (_currentSessionMutex)
            {
                if (!Equals(sender, _currentSession))
                {
                    _logger.Debug("Ignoring playback info changed event: Sender is not the current session");
                    return;
                }
            }

            try
            {
                var playbackInfo = sender.GetPlaybackInfo();
                var currentIsPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (TrySetIsPlaying(currentIsPlaying))
                {
                    LogEventInvocationIfFailed(IsPlayingChanged, this, currentIsPlaying);
                }

                var currentShuffle = playbackInfo?.IsShuffleActive ?? false;
                if (TrySetShuffle(currentShuffle))
                {
                    LogEventInvocationIfFailed(ShuffleChanged, this, currentShuffle);
                }

                var currentRepeatMode = playbackInfo?.AutoRepeatMode.ToRepeatMode() ?? RepeatMode.Off;
                if (TrySetRepeatMode(currentRepeatMode))
                {
                    LogEventInvocationIfFailed(RepeatModeChanged, this, currentRepeatMode);
                }

                CurrentSessionType = playbackInfo?.PlaybackType?.ToString() ?? string.Empty;

                var playbackControls = playbackInfo?.Controls;
                if (playbackControls == null)
                {
                    CurrentSessionCapabilities = string.Empty;
                }
                else
                {
                    var isPlayPauseCapable = playbackControls.IsPlayEnabled || playbackControls.IsPauseEnabled || playbackControls.IsPlayPauseToggleEnabled;
                    var isNextPreviousCapable = playbackControls.IsNextEnabled || playbackControls.IsPreviousEnabled;
                    CurrentSessionCapabilities = $"Play/Pause={isPlayPauseCapable}; Next/Previous={isNextPreviousCapable}; Progress={playbackControls.IsPlaybackPositionEnabled}; Shuffle={playbackControls.IsShuffleEnabled}; Repeat={playbackControls.IsRepeatEnabled}";

                    // If the playback position capability has changed, timeline and media properties are updated to include the track length and position.
                    // Skip updating them if this is during a session update, since they'll already be called anyway.
                    if (TrySetIsPlaybackPositionEnabled(playbackControls.IsPlaybackPositionEnabled) && !updatingSession)
                    {
                        OnTimelinePropertiesChanged(sender, null);
                        await OnMediaPropertiesChangedAsync(sender, null);
                    }
                }
            }
            catch (Exception e)
            {
                _logger.Error(e);
            }
        }

        private void OnTimelinePropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper sender, TimelinePropertiesChangedEventArgs args)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring track progress changed event: Sender is null");
                return;
            }

            lock (_currentSessionMutex)
            {
                if (!Equals(sender, _currentSession))
                {
                    _logger.Debug("Ignoring track progress changed event: Sender is not the current session");
                    return;
                }
            }

            try
            {
                // Some apps (I'm looking at you Groove Music) don't support changing the playback postition, but
                // still fire a timeline properties changed event containing the initial timeline state when the
                // session is first initiated.
                if (sender.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled == false)
                {
                    _logger.Warn("Ignoring track progress changed event: Current session does not support setting playback position");

                    // Ensure all subscribers know that track progress has not changed
                    ResetTrackProgress();
                    return;
                }

                var currentTrackProgress = sender.GetTimelineProperties()?.Position;
                if (currentTrackProgress.HasValue && TrySetTrackProgress(currentTrackProgress.Value))
                {
                    LogEventInvocationIfFailed(TrackProgressChanged, this, currentTrackProgress.Value);
                }
            }
            catch (Exception e)
            {
                _logger.Error(e);
            }
        }

        private async void OnMediaPropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper sender, MediaPropertiesChangedEventArgs args)
        {
            await OnMediaPropertiesChangedAsync(sender, args);
        }

        private async Task OnMediaPropertiesChangedAsync(IGlobalSystemMediaTransportControlsSessionWrapper sender, MediaPropertiesChangedEventArgs args)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring track info changed event: Sender is null");
                return;
            }

            lock (_currentSessionMutex)
            {
                if (!Equals(sender, _currentSession))
                {
                    _logger.Debug("Ignoring track info changed event: Sender is not the current session");
                    return;
                }
            }

            // We need to use a semaphore here rather than a simple lock due to this critical section making async calls, which is disallowed under a lock
            _mediaPropertiesSemaphore.Wait();
            TrackInfoChangedEventArgs trackInfoChangedArgs = null;
            try
            {
                var mediaProperties = await sender.TryGetMediaPropertiesAsync();
                if (mediaProperties == null)
                {
                    // Intentionally not resetting state in this case.
                    // Playback in browsers has shown that sometimes switching tracks will emit an intermediate MediaPropertiesChanged
                    // event when there are no media properties available.
                    // This is then immediately followed by another event when the media properties for the new track are available.
                    // Everything still behaves as expected since when the session in the browser goes away we either receive
                    // a new session or null if none are available, and everything is updated accordingly.
                    _logger.Debug("Ignoring track info changed event: Media properties object is null");
                    return;
                }

                // Only set the track length for sessions that support setting the playback position.
                // This prevents the user from being able to change the track position when it's not supported.
                var trackLength = TimeSpan.Zero;
                if (sender.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled == true)
                {
                    var trackEndTime = sender.GetTimelineProperties()?.EndTime;
                    if (trackEndTime.HasValue)
                    {
                        trackLength = trackEndTime.Value.Duration();
                    }
                    else
                    {
                        _logger.Debug("Failed to get track length from timeline properties. Defaulting to zero.");
                    }
                }
                else
                {
                    _logger.Warn("Ignoring track length: Current session does not support setting playback position");
                }

                // Try to convert the album art thumbnail.
                // Always take the new album art, regardless of whether the artist/album actually changed.
                // This is because the change to album art can be received as a separate event invocation from
                // the change to the rest of the track info, so we don't actually have any reliable way to know
                // whether the album art has changed prior to reading it.
                var (albumArt, albumArtError) = await mediaProperties.Thumbnail.TryToImageAsync();
                if (albumArt == null)
                {
                    _logger.Debug($"Failed to read album art: {albumArtError}");
                }

                // Convert media properties to event args to update track info
                trackInfoChangedArgs = new TrackInfoChangedEventArgs
                {
                    TrackName = mediaProperties.Title,
                    Artist = mediaProperties.Artist,
                    Album = mediaProperties.AlbumTitle,
                    TrackLength = trackLength,
                    AlbumArt = albumArt
                };

                // Ensure the old album art image is disposed
                using (var oldAlbumArt = _albumArt)
                {
                    _albumArt = albumArt;
                }
            }
            catch (Exception e)
            {
                _logger.Error(e);
            }
            finally
            {
                _mediaPropertiesSemaphore.Release();
            }

            // Always raise the TrackInfoChanged event if we were able to compose TrackInfoChangedArgs.
            // Unlike other state changes we intentionally do not hold and compare the values for track info
            // to determine whether the event should be raised only when those values change.
            // This is because sometimes the change to album art is received as a separate event invocation
            // after the other track info has already been updated, and comparing the album art for each
            // invocation would be unnecessarily expensive.
            // Instead we simply always update the track info regardless of what, if any, changes there were.
            if (trackInfoChangedArgs != null)
            {
                LogEventInvocationIfFailed(TrackInfoChanged, this, trackInfoChangedArgs);
            }
        }
        #endregion Session Event Handler Delegates

        #region State Management

        private void ResetTrackInfo()
        {
            var emptyTrackInfoChangedArgs = new TrackInfoChangedEventArgs
            {
                AlbumArt = null  // Must be null to ensure we reset to the placeholder art
            };

            _mediaPropertiesSemaphore.Wait();
            try
            {
                // Ensure the old album art image is disposed
                using (var oldAlbumArt = _albumArt)
                {
                    _albumArt = null;
                }
            }
            finally
            {
                _mediaPropertiesSemaphore.Release();
            }

            LogEventInvocationIfFailed(TrackInfoChanged, this, emptyTrackInfoChangedArgs);
        }

        private void ResetTrackProgress()
        {
            var newTrackProgress = TimeSpan.Zero;
            if (TrySetTrackProgress(newTrackProgress))
            {
                LogEventInvocationIfFailed(TrackProgressChanged, this, newTrackProgress);
            }
        }

        private async Task ResetPlaybackInfoAsync()
        {
            var newIsPlaying = false;
            if (TrySetIsPlaying(newIsPlaying))
            {
                LogEventInvocationIfFailed(IsPlayingChanged, this, newIsPlaying);
            }

            var newShuffle = false;
            if (TrySetShuffle(newShuffle))
            {
                LogEventInvocationIfFailed(ShuffleChanged, this, newShuffle);
            }

            var newRepeatMode = RepeatMode.Off;
            if (TrySetRepeatMode(newRepeatMode))
            {
                LogEventInvocationIfFailed(RepeatModeChanged, this, newRepeatMode);
            }

            var newIsPlaybackPositionEnabled = false;
            if (TrySetIsPlaybackPositionEnabled(newIsPlaybackPositionEnabled))
            {
                IGlobalSystemMediaTransportControlsSessionWrapper session;
                lock (_currentSessionMutex)
                {
                    session = _currentSession;
                }
                OnTimelinePropertiesChanged(session, null);
                await OnMediaPropertiesChangedAsync(session, null);
            }

            CurrentSessionType = string.Empty;
            CurrentSessionCapabilities = string.Empty;
        }

        private bool TrySetIsPlaying(bool newIsPlaying)
        {
            lock (_isPlayingMutex)
            {
                if (newIsPlaying == _isPlaying)
                {
                    return false;
                }

                _isPlaying = newIsPlaying;
                return true;
            }
        }

        private bool TrySetShuffle(bool newShuffle)
        {
            lock (_shuffleMutex)
            {
                if (newShuffle == _shuffle)
                {
                    return false;
                }

                _shuffle = newShuffle;
                return true;
            }
        }

        private bool TrySetRepeatMode(RepeatMode newRepeatMode)
        {
            lock (_repeatModeMutex)
            {
                if (newRepeatMode == _repeatMode)
                {
                    return false;
                }

                _repeatMode = newRepeatMode;
                return true;
            }
        }

        private bool TrySetIsPlaybackPositionEnabled(bool newIsPlaybackPositionEnabled)
        {
            lock (_isPlaybackProgressEnabledMutex)
            {
                if (newIsPlaybackPositionEnabled == _isPlaybackPositionEnabled)
                {
                    return false;
                }

                _isPlaybackPositionEnabled = newIsPlaybackPositionEnabled;
                return true;
            }
        }

        private bool TrySetTrackProgress(TimeSpan newTrackProgress)
        {
            lock (_trackProgressMutex)
            {
                if (newTrackProgress == _trackProgress)
                {
                    return false;
                }

                _trackProgress = newTrackProgress;
                return true;
            }
        }
        #endregion State Management

        #region Setting Event Handler Delegates

        private void OnMusicSessionsOnlySettingChanged(bool newMusicSessionsOnlyValue) => OnCurrentSessionRestrictionSettingChanged(newMusicSessionsOnlyValue, null);

        private void OnSessionSourceDisallowListSettingChanged(IList<string> newSessionSourceDisallowListValue) => OnCurrentSessionRestrictionSettingChanged(null, newSessionSourceDisallowListValue);

        private void OnCurrentSessionRestrictionSettingChanged(bool? newMusicSessionsOnlyValue, IList<string> newSessionSourceDisallowListValue, [CallerMemberName] string caller = null)
        {
            IGlobalSystemMediaTransportControlsSessionManagerWrapper currentSessionManager;
            lock (_sessionManagerMutex)
            {
                currentSessionManager = _sessionManager;
            }

            if (newMusicSessionsOnlyValue == true || newSessionSourceDisallowListValue?.Count > 0)
            {
                _logger.Info($"Settings restricting the current session enabled. Looking for better session. SettingChanged='{caller}'");
                OnSessionsChanged(currentSessionManager, null);
            }
            else
            {
                _logger.Info($"All settings restricting the current session disabled. Defaulting to the current session. SettingChanged='{caller}'");
                OnCurrentSessionChanged(currentSessionManager, null);
            }
        }
        #endregion Setting Event Handler Delegates

        #region Helpers
        private IGlobalSystemMediaTransportControlsSessionWrapper GetNextBestSession(IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper> sessions)
        {
            if (sessions == null || sessions.Count() == 0)
            {
                return null;
            }

            try
            {
                // We only care about sessions for sources that have not been disallowed by the user
                var candidateSessions = sessions.Where(session => IsSessionAllowed(session, out _));

                if (candidateSessions.Count() == 0)
                {
                    return null;
                }

                if (candidateSessions.Count() == 1)
                {
                    return candidateSessions.First();
                }

                // When there is more than one session, select the one in the "most active" playback state
                var candidateSessionsByPlaybackStatus = candidateSessions.GroupBy(session => session.GetPlaybackInfo().PlaybackStatus);
                foreach (var playbackStatus in SupportedPlaybackStatusesInPriorityOrder)
                {
                    var candidateSession = candidateSessionsByPlaybackStatus.FirstInGroupOrDefault(playbackStatus);
                    if (candidateSession != null)
                    {
                        return candidateSession;
                    }
                }
            }
            catch (Exception e)
            {
                _logger.Error(e);
            }

            return null;
        }

        private bool AreCurrentSessionRestrictionSettingsEnabled(out string message)
        {
            lock (_musicSessionsOnlyMutex)
            {
                if (_musicSessionsOnly)
                {
                    message = "User has enabled music sessions only.";
                    return true;
                }
            }

            lock (_sessionSourceDisallowListMutex)
            {
                if (_disallowedAppUserModelIds.Count() > 0)
                {
                    message = $"User has disallowed some session sources. DisallowedAppUserModelIds='{_disallowedAppUserModelIdsDisplayText}'";
                    return true;
                }
            }

            message = string.Empty;
            return false;
        }

        private bool IsSessionAllowed(IGlobalSystemMediaTransportControlsSessionWrapper session, out string disallowMessage)
        {
            disallowMessage = string.Empty;
            if (session == null)
            {
                return true;
            }

            // Check whether the session playback type has been disallowed by the user
            var sessionPlaybackType = session.GetPlaybackInfo()?.PlaybackType;
            if (sessionPlaybackType != null && sessionPlaybackType != MediaPlaybackType.Music)
            {
                // Only aquire the lock if the setting is applicable to the current state
                lock (_musicSessionsOnlyMutex)
                {
                    if (_musicSessionsOnly)
                    {
                        disallowMessage = $"Session playback type is not music, and user has enabled music sessions only. PlaybackType='{sessionPlaybackType}'";
                        return false;
                    }
                }
            }

            // Check whether the session source has been disallowed by the user
            var sessionSourceAppUserModelId = session.SourceAppUserModelId;
            if (!string.IsNullOrWhiteSpace(sessionSourceAppUserModelId))
            {
                // Only aquire the lock if the setting is applicable to the current state
                lock (_sessionSourceDisallowListMutex)
                {
                    if (_disallowedAppUserModelIds.Contains(sessionSourceAppUserModelId))
                    {
                        disallowMessage = $"Session source is disallowed by user setting. SourceAppUserModelId='{sessionSourceAppUserModelId}'; DisallowedAppUserModelIds='{_disallowedAppUserModelIdsDisplayText}'";
                        return false;
                    }
                }
            }

            return true;
        }

        private void LogSessionCapabilities(IGlobalSystemMediaTransportControlsSessionWrapper session)
        {
            // These capabilities can change based on the current session state.
            // For example, when media is already playing "IsPlayEnabled" is false and "IsPauseEnabled" is true, and the opposite is the case when media is paused.
            // Likewise, when there is no next track queued "IsNextEnabled" may be false.
            var sessionControls = session?.GetPlaybackInfo()?.Controls;
            _logger.Debug($"New session for: '{session?.SourceAppUserModelId}'. Capabilities: " +
                $"Play={sessionControls?.IsPlayEnabled}; " +
                $"Pause={sessionControls?.IsPauseEnabled}; " +
                $"Next={sessionControls?.IsNextEnabled}; " +
                $"Previous={sessionControls?.IsPreviousEnabled}; " +
                $"Repeat={sessionControls?.IsRepeatEnabled}; " +
                $"Shuffle={sessionControls?.IsShuffleEnabled}; " +
                $"PlaybackPosition={sessionControls?.IsPlaybackPositionEnabled}; ");
        }

        private void LogEventInvocationIfFailed<T>(EventHandler<T> eventHandler, object sender, T args)
        {
            // Sanity check in debug builds to catch event invocations while locked.
            // Monitor.IsEntered should be sufficient since we only care that the event isn't being raised from within a locked context,
            // which by definition only applies to the current thread.
            // Unfortunately it's not possible to perfom a similar check for a semaphore, since semaphores are not thread affined.
            Debug.Assert(!Monitor.IsEntered(_currentSessionMutex), "CurrentSession lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_sessionManagerMutex), "SessionManager lock held during event invocation");

            Debug.Assert(!Monitor.IsEntered(_isPlayingMutex), "IsPlaying lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_trackProgressMutex), "TrackProgress lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_shuffleMutex), "Shuffle lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_repeatModeMutex), "RepeatMode lock held during event invocation");

            Debug.Assert(!Monitor.IsEntered(_currentSessionSourceMutex), "CurrentSessionSource lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_sessionSourceDisallowListMutex), "SessionSourceDisallowList lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_currentSessionTypeMutex), "CurrentSessionType lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_musicSessionsOnlyMutex), "MusicSessionsOnly lock held during event invocation");
            Debug.Assert(!Monitor.IsEntered(_currentSessionCapabilitiesMutex), "CurrentSessionCapabilities lock held during event invocation");

            if (eventHandler == null)
            {
                _logger.Error($"Event handler is null. ArgsType={typeof(T)}");
            }
            else
            {
                try
                {
                    eventHandler.Invoke(sender, args);
                }
                catch (Exception e)
                {
                    _logger.Error(e);
                }
            }
        }

        private async Task LogPlayerCommandIfFailed(Func<Task<bool>> command, [CallerMemberName] string caller = null)
        {
            try
            {
                var success = await command();
                if (!success)
                {
                    _logger.Warn($"Player command failed: '{caller}'");
                }
            }
            catch (Exception e)
            {
                _logger.Error(e);
            }
        }
        #endregion Helpers
    }
}
