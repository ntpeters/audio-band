using AudioBand.AudioSource;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;
using WindowsAudioSource.Extensions;
using WindowsAudioSource.Wrappers;

namespace WindowsAudioSource
{
    /// <summary>
    /// Audio source integrating with Windows to provided information, change notifications, and playback controls for the current media session.
    /// </summary>
    /// <remarks>
    /// Only apps that natively integrate with the Windows media APIs to expose their playing
    /// media can be supported by this audio source. Additionally, some apps that do provide
    /// this integration may not support all available controls, such as showing or changing
    /// the track progress.
    /// </remarks>
    /// <inheritdoc cref="IAudioSource"/>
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
        /// <summary>
        /// List of valid playback statuses, in order of preference, to use when searching for a new session in
        /// <see cref="GetNextBestSession(IReadOnlyList{IGlobalSystemMediaTransportControlsSessionWrapper})"/>.
        /// </summary>
        /// <remarks>
        /// The ordering here is based on which playback statuses are more likely to be the one that the user might
        /// want when multiple sessions of varing playback statuses exist. Essentially this means choosing the session
        /// in the "most active" playback state.
        /// </remarks>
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

        /// <summary>
        /// Gets a string that describes the capabilities of the current session.
        /// </summary>
        /// <remarks>
        /// Read-only setting to provide information to the user about the current session capabilities to help understand why
        /// certain controls may not currently be available or working as expected.
        /// <br/>
        /// Value determined by the <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.Controls"/>
        /// property for the playback info of the current session.
        /// </remarks>
        /// <value>String describing the capabilities of the current session.</value>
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

        /// <summary>
        /// Gets the <c>AppUserModelId</c> of the current session source app.
        /// </summary>
        /// <remarks>
        /// Read-only setting to provide the source <c>AppUserModelId</c> of the current session to the the user for
        /// use with the <see cref="SessionSourceDisallowList"/> setting.
        /// <br/>
        /// Value determined by the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.SourceAppUserModelId"/>
        /// property for the current session.
        /// </remarks>
        /// <value>The <c>AppUserModelId</c> of the current session source app.</value>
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

        /// <summary>
        /// Gets the media type of the current session.
        /// </summary>
        /// <remarks>
        /// Read-only setting to provide the media type of the current session to the the user to help determine
        /// whether they may want to enable the <see cref="MusicSessionsOnly"/> setting.
        /// <br/>
        /// Value determined by the <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.PlaybackType"/>
        /// property for the playback info of the current session.
        /// </remarks>
        /// <value>The media type of the current session.</value>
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

        /// <summary>
        /// When enabled, only sessions with a media playback type of <see cref="MediaPlaybackType.Music"/> will be accepted
        /// as the current session.
        /// </summary>
        /// <remarks>
        /// When this setting is enabled, the audio source may no longer use the session that Windows designates as the "current session".
        /// Instead, all available sessions will be searched to find one that satisfies the current value of both the
        /// <see cref="MusicSessionsOnly"/> and <see cref="SessionSourceDisallowList"/> settings.
        /// Of those sessions that satisfy both settings, the first one with the most active (ie. Playing > Paused > Changing > Stopped)
        /// <see cref="GlobalSystemMediaTransportControlsSessionPlaybackStatus"/> will be selected.
        /// This may result in unexpected behavior by potentially selecting a session that the user does not want.
        /// </remarks>
        /// <value>True to enable or false to disable this setting.</value>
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
                LogEventInvocationIfFailed(MusicSessionsOnlySettingChanged, this, newMusicSessionsOnlyValue);
            }
        }

        /// <summary>
        /// When non-empty, only sessions with an <c>AppUserModelId</c> not matching those in this list will be accepted
        /// as the current session.
        /// Any empty values in this list will be removed when setting its value.
        /// </summary>
        /// <remarks>
        /// When this setting is enabled, the audio source may no longer use the session that Windows designates as the "current session".
        /// Instead, all available sessions will be searched to find one that satisfies the current value of both the
        /// <see cref="MusicSessionsOnly"/> and <see cref="SessionSourceDisallowList"/> settings.
        /// Of those sessions that satisfy both settings, the first one with the most active (ie. Playing > Paused > Changing > Stopped)
        /// <see cref="GlobalSystemMediaTransportControlsSessionPlaybackStatus"/> will be selected.
        /// This may result in unexpected behavior by potentially selecting a session that the user does not want.
        /// </remarks>
        /// <value>Comma-separated list of <c>AppUserModelId</c>s to disallow.</value>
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
                    LogEventInvocationIfFailed(SessionSourceDisallowListSettingChanged, this, newDisallowedAppUserModelIdsValue);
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
        /// <remarks>
        /// This name will change to include a suffix denoting it as not supported if the current version of Windows does not support
        /// the APIs required for the integrations provided by this audio source.
        /// </remarks>
        /// <inheritdoc/>
        public string Name => IsWindowsVersionSupported ? "Windows" : "Windows (Not Supported)";

        public IAudioSourceLogger Logger { get; set; }

        /// <summary>
        /// Gets the version of the audio source.
        /// </summary>
        /// <remarks>
        /// Exposing a version for the audio source independent of the AudioBand version is useful for diagnosing unexpected
        /// inconsistences in behavior from the logs.
        /// <br/>
        /// Specifically, local builds do not always seem to correctly copy the updated audio source binary into place when
        /// the local build of AudioBand is installed, so being able to quickly compare the versions in the logs helps to
        /// quickly identify when this happens. Inexplicably, this behavior still occasionally happens even when the
        /// AudioBand toolbar is disabled and explorer is killed prior to running a rebuild.
        /// </remarks>
        public string Version => _assemblyCustomAttributeProvider.GetCustomAttribute<AssemblyInformationalVersionAttribute>(Assembly.GetExecutingAssembly()).GetInformationalOrDevelopmentVersion();
        #endregion Public Properties

        #region Events
        public event EventHandler<SettingChangedEventArgs> SettingChanged;

        public event EventHandler<TrackInfoChangedEventArgs> TrackInfoChanged;

        public event EventHandler<bool> IsPlayingChanged;

        public event EventHandler<TimeSpan> TrackProgressChanged;

        /// <remarks>
        /// Changes to the volume are not supported by this audio source.
        /// </remarks>
        /// <inheritdoc/>
        public event EventHandler<float> VolumeChanged
        {
            add
            {
                _logger.Error($"Ignoring {nameof(VolumeChanged)} event handler add: Changes to volume are not supported by this audio source!");
            }

            remove
            {
                _logger.Error($"Ignoring {nameof(VolumeChanged)} event handler remove: Changes to volume are not supported by this audio source!");
            }
        }

        public event EventHandler<bool> ShuffleChanged;

        public event EventHandler<RepeatMode> RepeatModeChanged;
        #endregion Events

        #region Internal Events
        /// <summary>
        /// Occurs when the <see cref="MusicSessionsOnly"/> setting changes.
        /// </summary>
        private event EventHandler<bool> MusicSessionsOnlySettingChanged;

        /// <summary>
        /// Occurs when the <see cref="SessionSourceDisallowList"/> setting changes.
        /// </summary>
        private event EventHandler<IList<string>> SessionSourceDisallowListSettingChanged;
        #endregion Internal Events

        #region Private Properties
        /// <summary>
        /// Checks if the required API contract for the integrations provided by this audio source is available in the current version of Windows.
        /// </summary>
        /// <value>True if the current version of Windows supports the APIs required by this audio source, false otherwise.</value>
        private bool IsWindowsVersionSupported => _apiInformationProvider.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 7);
        #endregion Private Properties

        #region Instance Variables
        private readonly IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory _windowsAudioSessionManagerFactory;
        private readonly IApiInformationProvider _apiInformationProvider;
        private readonly IAssemblyCustomAttributeProvider _assemblyCustomAttributeProvider;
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
        /// <summary>
        /// Instantiates a new <see cref="WindowsAudioSource"/> with the default implementations of <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory"/> and
        /// <see cref="IApiInformationProvider"/>.
        /// </summary>
        public WindowsAudioSource()
            : this(new GlobalSystemMediaTransportControlsSessionManagerWrapperFactory(), new ApiInformationProvider(), new AssemblyCustomAttributeProvider())
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="WindowsAudioSource"/> with the provided <paramref name="windowsAudioSessionManagerFactory"/>,
        /// <paramref name="apiInformationProvider"/>, and <paramref name="assemblyCustomAttributeProvider"/>.
        /// </summary>
        /// <remarks>
        /// This constructor is provided mainly to support dependency injection for testing.
        /// </remarks>
        /// <param name="windowsAudioSessionManagerFactory">Session manager factory to use for getting a session manager instance.</param>
        /// <param name="apiInformationProvider">API information provider to use for determining whether the current version of Windows is supported.</param>
        /// <param name="assemblyCustomAttributeProvider">Provider used to retrieve custom attributes from an assembly.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="windowsAudioSessionManagerFactory"/>, <paramref name="apiInformationProvider"/>, or <paramref name="assemblyCustomAttributeProvider"/> is null.
        /// </exception>
        public WindowsAudioSource(IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory windowsAudioSessionManagerFactory, IApiInformationProvider apiInformationProvider, IAssemblyCustomAttributeProvider assemblyCustomAttributeProvider)
        {
            _windowsAudioSessionManagerFactory = windowsAudioSessionManagerFactory ?? throw new ArgumentNullException(nameof(windowsAudioSessionManagerFactory));
            _apiInformationProvider = apiInformationProvider ?? throw new ArgumentNullException(nameof(apiInformationProvider));
            _assemblyCustomAttributeProvider = assemblyCustomAttributeProvider ?? throw new ArgumentNullException(nameof(assemblyCustomAttributeProvider));

            // Intentionally not locking around current session here as it would cause too much contention due to the lock being acquired for every log call
            // This is only for log attribution, so it's not an issue if it's not always 100% accurate
            _logger = new SessionLogger(() => Logger, () => _currentSession?.SourceAppUserModelId);

            // The astute reader may notice that we never unsubscribe from these events, which at a glance might seem like a terrible idea that introduces memory leaks.
            // However, since these events and their handlers are internal to this class no external references can exist that would otherwise prevent garbage collection.
            // Since we're subscribing in the constructor it may be logical to think that we should unsubscribe in the destructor, but as noted above that's unnecessary
            // in this case and under normal circumstances doing so wouldn't matter since the when an external reference is still held due to an event the object would
            // never become eligible for collection and would never be finalized.
            MusicSessionsOnlySettingChanged += OnMusicSessionsOnlySettingChanged;
            SessionSourceDisallowListSettingChanged += OnSessionSourceDisallowListSettingChanged;
        }
        #endregion Constructors

        #region Activation
        public async Task ActivateAsync()
        {
            _logger.Info($"Activating Windows audio source. Version: '{Version}'");

            if (!IsWindowsVersionSupported)
            {
                _logger.Error("Windows audio source is only supported on Windows 10 version 1809 and later");
                return;
            }

            var sessionManager = await _windowsAudioSessionManagerFactory.GetInstanceAsync();
            await SetSessionManagerAsync(sessionManager);
        }

        public async Task DeactivateAsync()
        {
            _logger.Info($"Deactivating Windows audio source");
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

        /// <remarks>
        /// Calls to this method will be ignored if the current session does not support setting the playback position.
        /// If called when setting the playback position is not supported, a <see cref="TrackProgressChanged"/> event
        /// will be raised with a value of <see cref="TimeSpan.Zero"/> to attempt resetting the UI progress change.
        /// </remarks>
        /// <inheritdoc/>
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

        /// <remarks>
        /// Setting the volume is not supported by this audio source.
        /// </remarks>
        /// <inheritdoc/>
        public Task SetVolumeAsync(float newVolume)
        {
            _logger.Error("Ignoring set volume command: Setting the volume is not supported by this audio source!");
            return Task.CompletedTask;
        }
        #endregion Controls

        #region Session Management
        /// <summary>
        /// Sets the session manager, and sets the current session based on the new session manager and current user settings.
        /// </summary>
        /// <remarks>
        /// When a null value is provided for the new session manager all state is reset.
        /// </remarks>
        /// <param name="newSessionManager">New session manager to set.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of setting the session manager.</returns>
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

        /// <summary>
        /// Sets the current session, and sets up the current state based on the new session.
        /// </summary>
        /// <remarks>
        /// The provided session may be rejected if it is disallowed by current user settings.
        /// <br/>
        /// When a null value is provided for the new session all state is reset.
        /// </remarks>
        /// <param name="newCurrentSession"></param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of setting the current session.</returns>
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
                await ResetPlaybackInfoAsync(updatingSession: true);
                ResetTrackInfo();
                ResetTrackProgress();
            }
        }
        #endregion Session Management

        #region Session Manager Event Handler Delegates
        /// <summary>
        /// Event handler for the <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper.CurrentSessionChanged"/> event.
        /// </summary>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        private async void OnCurrentSessionChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, CurrentSessionChangedEventArgs args)
        {
            await OnCurrentSessionChangedAsync(sender, args);
        }

        /// <summary>
        /// Asynchronous counterpart to <see cref="OnCurrentSessionChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs)"/>.
        /// Used to allow direct calls to be properly awaited from other asynchronous methods.
        /// </summary>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling the current session changing.</returns>
        private async Task OnCurrentSessionChangedAsync(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, CurrentSessionChangedEventArgs args)
        {
            if (sender == null)
            {
                _logger.Debug("Ignoring current session changed event: Sender is null");
                return;
            }

            await SetCurrentSessionAsync(sender.GetCurrentSession());
        }

        /// <summary>
        /// Event handler for the <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper.SessionsChanged"/> event.
        /// </summary>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        private async void OnSessionsChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper sender, SessionsChangedEventArgs args)
        {
            await OnSessionsChangedAsync(sender, args);
        }

        /// <summary>
        /// Asynchronous counterpart to <see cref="OnSessionsChanged(IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs)"/>.
        /// Used to allow direct calls to be properly awaited from other asynchronous methods.
        /// </summary>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling a change in available sessions.</returns>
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
                        disallowMessage = $"Current session is null and settings restricting the current session are enabled: {restrictionSettingsMessage}";
                    }
                    else
                    {
                        // If no session restriction settings are enabled then the current session being null is entirely valid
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
        /// <summary>
        /// Event handler for the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// Updates playing state, shuffle, and repeat mode based on the playback info and raises <see cref="IsPlayingChanged"/>,
        /// <see cref="ShuffleChanged"/>, and <see cref="RepeatModeChanged"/> if each of the respective values changed.
        /// </summary>
        /// <remarks>
        /// When this method detects a change to the <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/>
        /// property for the current session, it will call the <see cref="OnTimelinePropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs)"/>
        /// and <see cref="OnMediaPropertiesChangedAsync(IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs)"/> event handlers
        /// to ensure that all state dependent on the value of that property is updated accordingly.
        /// </remarks>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        private async void OnPlaybackInfoChanged(IGlobalSystemMediaTransportControlsSessionWrapper sender, PlaybackInfoChangedEventArgs args)
        {
            await OnPlaybackInfoChangedAsync(sender, args);
        }

        /// <!-- The documentation for this method (except for extra remarks and specifics to this method) is mostly inherited from OnPlaybackInfoChanged to reduce duplication. -->
        /// <remarks>
        /// Asynchronous counterpart to <see cref="OnPlaybackInfoChanged(IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs)"/>.
        /// Used to allow direct calls to be properly awaited from other asynchronous methods.
        /// <br/>
        /// <!-- Include the remarks from OnPlaybackInfoChanged here. -->
        /// <inheritdoc cref="OnPlaybackInfoChanged(IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs)"/>
        /// <br/>
        /// Calls to the timeline properties changed or media properties changed event handlers are skipped when <paramref name="updatingSession"/>
        /// is set to true, as a session update will already be calling those event handlers.
        /// </remarks>
        /// <param name="updatingSession">
        /// Set to true when this method is called as the result of a session update.
        /// Prevents this method from calling other event handlers that it otherwise would, since they would already be called as part of a session update.
        /// </param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling a change in playback info.</returns>
        /// <!-- Inherit tag placed last to ensure it only fills in fields that are missing. -->
        /// <inheritdoc cref="OnPlaybackInfoChanged(IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs)"/>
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

        /// <summary>
        /// Event handler for the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.TimelinePropertiesChanged"/> event.
        /// Updates track progress based on the timeline properties and raises <see cref="TrackProgressChanged"/> if the value changed.
        /// </summary>
        /// <remarks>
        /// If the sending session is not capable of setting the playback position, as determined by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/> property,
        /// then the timeline update will be ignored and a <see cref="TrackProgressChanged"/> event will be raised with a value
        /// of <see cref="TimeSpan.Zero"/> to ensure all subscribers know that the track progress has not changed.
        /// </remarks>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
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

        /// <summary>
        /// Event handler for the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.MediaPropertiesChanged"/> event.
        /// Updates track info based on the media properties and raises <see cref="TrackInfoChanged"/> regardless of whether the values changed or not.
        /// </summary>
        /// If the sending session is not capable of setting the playback position, as determined by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/> property,
        /// then the track length will be set to <see cref="TimeSpan.Zero"/> instead of the actual length to prevent the user
        /// from being able to change the track position in the UI.
        /// </remarks>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        private async void OnMediaPropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper sender, MediaPropertiesChangedEventArgs args)
        {
            await OnMediaPropertiesChangedAsync(sender, args);
        }

        /// <!-- The documentation for this method (except for extra remarks and specifics to this method) is mostly inherited from OnMediaPropertiesChanged to reduce duplication. -->
        /// <remarks>
        /// Asynchronous counterpart to <see cref="OnMediaPropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs)"/>.
        /// Used to allow direct calls to be properly awaited from other asynchronous methods.
        /// <br/>
        /// <!-- Include the remarks from OnMediaPropertiesChanged here. -->
        /// <inheritdoc cref="OnMediaPropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs)"/>
        /// </remarks>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling a change in media properties.</returns>
        /// <!-- Inherit tag placed last to ensure it only fills in fields that are missing. -->
        /// <inheritdoc cref="OnMediaPropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs)"/>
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
        /// <summary>
        /// Resets the track info to empty values and raises the <see cref="TrackInfoChanged"/> event regardless of whether the values changed or not.
        /// </summary>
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

        /// <summary>
        /// Resets the track progress to <see cref="TimeSpan.Zero"/> and raises the <see cref="TrackProgressChanged"/> event if the value changed.
        /// </summary>
        private void ResetTrackProgress()
        {
            var newTrackProgress = TimeSpan.Zero;
            if (TrySetTrackProgress(newTrackProgress))
            {
                LogEventInvocationIfFailed(TrackProgressChanged, this, newTrackProgress);
            }
        }

        /// <summary>
        /// Resets playing state, shuffle, and repeat mode and raises <see cref="IsPlayingChanged"/>, <see cref="ShuffleChanged"/>,
        /// and <see cref="RepeatModeChanged"/> if each of the respective values changed.
        /// Also resets the <see cref="CurrentSessionType"/> and <see cref="CurrentSessionCapabilities"/> settings and raises
        /// the <see cref="SettingChanged"/> event for each if their value changed.
        /// </summary>
        /// <remarks>
        /// This method also resets the internal playback position capability state, and if this results in a change to that value then
        /// it will call the <see cref="OnTimelinePropertiesChanged(IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs)"/>
        /// and <see cref="OnMediaPropertiesChangedAsync(IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs)"/> event handlers
        /// to ensure that all state dependent on the value of that property is updated accordingly.
        /// </remarks>
        /// <param name="updatingSession">
        /// Set to true when this method is called as the result of a session update.
        /// Prevents this method from calling other event handlers that it otherwise would, since they would already be called as part of a session update.
        /// </param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling a change in media properties.</returns>
        private async Task ResetPlaybackInfoAsync(bool updatingSession = false)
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

            // If this results in changing the playback position capability, timeline and media properties should be updated to remove the track length and position.
            // Skip updating them if this is during a session update, since they'll already be called anyway.
            var newIsPlaybackPositionEnabled = false;
            if (TrySetIsPlaybackPositionEnabled(newIsPlaybackPositionEnabled) && !updatingSession)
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

        /// <summary>
        /// Attempts to set the internal playing state value.
        /// </summary>
        /// <remarks>
        /// This value is only used for internal state tracking to determine if certain events need to be raised or actions need to be executed.
        /// </remarks>
        /// <param name="newIsPlaying">The new playing state.</param>
        /// <returns>True if the value changed, false otherwise.</returns>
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

        /// <summary>
        /// Attempts to set the internal shuffle state value.
        /// </summary>
        /// <remarks>
        /// This value is only used for internal state tracking to determine if certain events need to be raised or actions need to be executed.
        /// </remarks>
        /// <param name="newShuffle">The new shuffle state.</param>
        /// <returns>True if the value changed, false otherwise.</returns>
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

        /// <summary>
        /// Attempts to set the internal repeat mode state value.
        /// </summary>
        /// <remarks>
        /// This value is only used for internal state tracking to determine if certain events need to be raised or actions need to be executed.
        /// </remarks>
        /// <param name="newRepeatMode">The new repeat mode state.</param>
        /// <returns>True if the value changed, false otherwise.</returns>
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

        /// <summary>
        /// Attempts to set the internal playback position capability state value.
        /// </summary>
        /// <remarks>
        /// This value is only used for internal state tracking to determine if certain events need to be raised or actions need to be executed.
        /// </remarks>
        /// <param name="newIsPlaybackPositionEnabled">The new playback position cabability state.</param>
        /// <returns>True if the value changed, false otherwise.</returns>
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

        /// <summary>
        /// Attempts to set the internal track progress state value.
        /// </summary>
        /// <remarks>
        /// This value is only used for internal state tracking to determine if certain events need to be raised or actions need to be executed.
        /// </remarks>
        /// <param name="newTrackProgress">The new track progress state.</param>
        /// <returns>True if the value changed, false otherwise.</returns>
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
        /// <summary>
        /// Handles changes to the <see cref="MusicSessionsOnly"/> setting.
        /// </summary>
        /// <remarks>
        /// When enabled, the currently available sessions will be searched to find ones that satisfy user settings and the one in the most active playback state is selected.
        /// </remarks>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="newMusicSessionsOnlyValue">The new value of the <see cref="MusicSessionsOnly"/> setting.</param>
        private async void OnMusicSessionsOnlySettingChanged(object sender, bool newMusicSessionsOnlyValue)
        {
            await OnCurrentSessionRestrictionSettingChangedAsync(newMusicSessionsOnlyValue, null);
        }

        /// <summary>
        /// Handles changes to the <see cref="SessionSourceDisallowList"/> setting.
        /// </summary>
        /// <remarks>
        /// When enabled, the currently available sessions will be searched to find ones that satisfy user settings and the one in the most active playback state is selected.
        /// </remarks>
        /// <param name="sender">Object that raised the event.</param>
        /// <param name="newSessionSourceDisallowListValue">The new value of the <see cref="SessionSourceDisallowList"/> setting.</param>
        private async void OnSessionSourceDisallowListSettingChanged(object sender, IList<string> newSessionSourceDisallowListValue)
        {
            await OnCurrentSessionRestrictionSettingChangedAsync(null, newSessionSourceDisallowListValue);
        }

        /// <summary>
        /// Common handler for changes to settings that restrict the current session.
        /// </summary>
        /// When any of these settings is enabled, the currently available sessions will be searched to find ones that satisfy user settings
        /// and the one in the most active playback state is selected.
        /// <param name="newMusicSessionsOnlyValue">The new value of the <see cref="MusicSessionsOnly"/> setting, or null for no change.</param>
        /// <param name="newSessionSourceDisallowListValue">The new value of the <see cref="SessionSourceDisallowList"/> setting, or null for no change.</param>
        /// <param name="caller">The calling method.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of handling a change to a setting restricting the current session.</returns>
        private async Task OnCurrentSessionRestrictionSettingChangedAsync(bool? newMusicSessionsOnlyValue, IList<string> newSessionSourceDisallowListValue, [CallerMemberName] string caller = null)
        {
            IGlobalSystemMediaTransportControlsSessionManagerWrapper currentSessionManager;
            lock (_sessionManagerMutex)
            {
                currentSessionManager = _sessionManager;
            }

            if (newMusicSessionsOnlyValue == true || newSessionSourceDisallowListValue?.Count > 0)
            {
                _logger.Info($"Settings restricting the current session enabled. Looking for better session. SettingChanged='{caller}'");
                await OnSessionsChangedAsync(currentSessionManager, null);
            }
            else
            {
                _logger.Info($"All settings restricting the current session disabled. Defaulting to the current session. SettingChanged='{caller}'");
                await OnCurrentSessionChangedAsync(currentSessionManager, null);
            }
        }
        #endregion Setting Event Handler Delegates

        #region Helpers
        /// <summary>
        /// Searches the given list of <paramref name="sessions"/> to find those that satisfy both of the <see cref="MusicSessionsOnly"/>
        /// and <see cref="SessionSourceDisallowList"/> settings, and select the one in the most active playback state.
        /// </summary>
        /// <param name="sessions">List of sessions to search.</param>
        /// <returns>A session that is allowed based on user settings, or null if none was found.</returns>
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

        /// <summary>
        /// Checks whether any settings restricting the current session are enabled.
        /// </summary>
        /// <param name="message">When the method returns true, contains a message describing the first setting that is enabled.</param>
        /// <returns>True when any setting restricting the current session is enabled, false otherwise.</returns>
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

        /// <summary>
        /// Determines whether the given <paramref name="session"/> is allowed to be set as the current session based on the current user settings.
        /// </summary>
        /// <param name="session">Session to check.</param>
        /// <param name="disallowMessage">When the method returns false, contains a message describing why the session is not allowed.</param>
        /// <returns>True when the session is not allowed, false otherwise.</returns>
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
                // Only acquire the lock if the setting is applicable to the current state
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
                // Only acquire the lock if the setting is applicable to the current state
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

        /// <summary>
        /// Logs the current capabilities of the given <paramref name="session"/>.
        /// </summary>
        /// <param name="session">Session to log the capabilities for.</param>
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
                $"PlaybackPosition={sessionControls?.IsPlaybackPositionEnabled}");
        }

        /// <summary>
        /// Invokes the given event with the provided sender and event arguments and logs any exceptions that happen, or logs an error if the event handler is null.
        /// </summary>
        /// <remarks>
        /// This method also performs some basic checks in debug builds prior to invoking the event to ensure no locks are being held on the current thread during event invocation.
        /// </remarks>
        /// <typeparam name="T">Type of the event arguments.</typeparam>
        /// <param name="eventHandler">Event to be invoked.</param>
        /// <param name="sender">Object raising the event.</param>
        /// <param name="args">Arguments sent with the event.</param>
        private void LogEventInvocationIfFailed<T>(EventHandler<T> eventHandler, object sender, T args)
        {
            // Sanity check in debug builds to catch event invocations while locked.
            // Monitor.IsEntered should be sufficient since we only care that the event isn't being raised from within a locked context,
            // which by definition only applies to the current thread.
            // Unfortunately it's not possible to perform a similar check for a semaphore, since semaphores are not thread affined.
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

        /// <summary>
        /// Invokes the given command and logs a warning if the command returns failure or logs an error if the command throws an exception.
        /// </summary>
        /// <param name="command">Command to invoke.</param>
        /// <param name="caller">The calling method.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation of invoking the command.</returns>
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
