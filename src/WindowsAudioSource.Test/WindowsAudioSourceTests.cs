using AudioBand.AudioSource;
using Moq;
using System;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;
using WindowsAudioSource.Extensions;
using WindowsAudioSource.Test.Helpers;
using WindowsAudioSource.Wrappers;
using Xunit;

namespace WindowsAudioSource.Test
{
    // TODO: Write some tests, yo!
    // - Creation => DONE
    // - Name property => DONE
    // - Controls => DONE
    // - Playback info changed
    // - Timeline properties changed
    // - Media properties changed
    // - Session changed
    // - Sessions changed
    // - Music sessions only setting changed
    // - Session disallow list setting changed
    // - Activate
    // - Deacivate
    public class WindowsAudioSourceTests
    {
        private Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory> _mockSessionManagerFactory;
        private Mock<IApiInformationProvider> _mockApiInformationProvider;
        private Mock<IAudioSourceLogger> _mockLogger;
        private WindowsAudioSource _audioSource;

        public WindowsAudioSourceTests()
        {
            _mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();

            _mockApiInformationProvider = new Mock<IApiInformationProvider>();
            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(true);

            _mockLogger = new Mock<IAudioSourceLogger>();

            _audioSource = new WindowsAudioSource(_mockSessionManagerFactory.Object, _mockApiInformationProvider.Object);
            _audioSource.Logger = _mockLogger.Object;
        }

        #region Creation
        [Fact]
        public void WindowsAudioSource_Create()
        {
            Assert.NotNull(new WindowsAudioSource());
        }

        [Fact]
        public void WindowsAudioSource_CreateWithDependencies()
        {
            // Use separate mocks here with no setup, since we expect the constructor not to call any methods on them
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();

            Assert.NotNull(new WindowsAudioSource(mockSessionManagerFactory.Object, mockApiInformationProvider.Object));
        }
        #endregion Creation

        #region Name Property
        [Theory]
        [InlineData(true, "Windows")]
        [InlineData(false, "Windows (Not Supported)")]
        public void WindowsAudioSource_GetName(bool isApiContractPresent, string expectedName)
        {
            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(isApiContractPresent);

            Assert.Equal(expectedName, _audioSource.Name);
            _mockApiInformationProvider.Verify(
                mock => mock.IsApiContractPresent(
                    It.Is<string>(contractName => contractName == "Windows.Foundation.UniversalApiContract"),
                    It.Is<ushort>(majorVersion => majorVersion == 7)),
                Times.Once);
        }
        #endregion Name Property

        // TODO: Activate tests:
        // - API contract not present => nothing happens
        // - Session manager set:
        //      - Session manager events subscribed
        //      - Session set (non-null):
        //          - Current session not allowed based on user settings => nothing happens
        //          - Current session events subscribed
        //          - CurrentSessionSource setting updated
        //          - Playback info updated:
        //              - IsPlayingChanged event raised
        //              - ShuffleChanged event raised
        //              - RepeatModeChanged event raised
        //              - CurrentSessionType setting updated
        //              - CurrentSessionCapabilities setting updated
        //          - Timeline properties updated:
        //              - TrackProgressChanged event raised
        //                  - IsPlaybackPositionEnabled => timeline position used
        //                  - !IsPlaybackPositionEnabled => reset to zero
        //          - Media properties updated:
        //              - TrackInfoChanged event raised
        //                  - IsPlaybackPositionEnabled => timeline end time used
        //                  - !IsPlaybackPositionEnabled => set to zero
        //      - Session set (null):
        //          - Nothing happens
        #region ActivateAsync
        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public async Task WindowsAudioSource_ActivateAsync(bool isApiContractPresent, int expectedEventAddInvocations)
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion ActivateAsync

        // TODO: Deactivate tests:
        // - Session manager set to null:
        //      - Session manager events unsubscribed
        //      - Session set to null:
        //          - Current session events unsubscribed
        //          - CurrentSessionSource setting cleared
        //      - Playback info reset:
        //          - IsPlayingChanged event raised with value of false
        //          - ShuffleChanged event raised with value of false
        //          - RepeatModeChanged event raised with value of off
        //          - CurrentSessionType setting cleared
        //          - CurrentSessionCapabilities setting cleared
        //      - Timeline properties reset:
        //          - TrackProgressChanged event raised with value of zero
        //      - Media properties reset:
        //          - TrackInfoChanged event raised with empty values and null art
        #region DeactivateAsync
        [Fact]
        public async Task WindowsAudioSource_DeactivateAsyncBeforeActivateAsync()
        {
            Assert.False(true, "Implement Me!");
        }

        [Fact]
        public async Task WindowsAudioSource_DeactivateAsyncAfterActivateAsync()
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion DeactivateAsync

        #region Controls
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_PlayTrackAsync(bool nullCurrentSession)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.PlayTrackAsync();

            session.Verify(mock => mock.TryPlayAsync(), Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_PauseTrackAsync(bool nullCurrentSession)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.PauseTrackAsync();

            session.Verify(mock => mock.TryPauseAsync(), Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_NextTrackAsync(bool nullCurrentSession)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.NextTrackAsync();

            session.Verify(mock => mock.TrySkipNextAsync(), Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_PreviousTrackAsync(bool nullCurrentSession)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.PreviousTrackAsync();

            session.Verify(mock => mock.TrySkipPreviousAsync(), Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_SetPlaybackProgressAsync(bool nullCurrentSession, bool isPlaybackPositionEnabled)
        {
            // Arrange
            var expectedProgress = TimeSpan.FromSeconds(42);
            var controls = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper>();
            controls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(isPlaybackPositionEnabled);
            var playbackInfo = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper>();
            playbackInfo.SetupGet(mock => mock.Controls).Returns(controls.Object);
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            session.Setup(mock => mock.GetPlaybackInfo()).Returns(playbackInfo.Object);
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);
            using (var eventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                // Act
                await _audioSource.ActivateAsync();
                await _audioSource.SetPlaybackProgressAsync(expectedProgress);

                // Assert
                session.Verify(mock => mock.TryChangePlaybackPositionAsync(
                    It.Is<long>(actualProgressTicks => expectedProgress.Ticks == actualProgressTicks)),
                    Times.Once().When(!nullCurrentSession && isPlaybackPositionEnabled));

                eventVerifier.Verify(
                    (actualSender, actualArgs) => _audioSource == actualSender && TimeSpan.Zero == actualArgs,
                    Times.Once().When(!nullCurrentSession && !isPlaybackPositionEnabled));
            }
        }

        [Theory]
        [InlineData(true, RepeatMode.Off, MediaPlaybackAutoRepeatMode.None)]
        [InlineData(false, RepeatMode.Off, MediaPlaybackAutoRepeatMode.None)]
        [InlineData(true, RepeatMode.RepeatContext, MediaPlaybackAutoRepeatMode.List)]
        [InlineData(false, RepeatMode.RepeatContext, MediaPlaybackAutoRepeatMode.List)]
        [InlineData(true, RepeatMode.RepeatTrack, MediaPlaybackAutoRepeatMode.Track)]
        [InlineData(false, RepeatMode.RepeatTrack, MediaPlaybackAutoRepeatMode.Track)]
        public async Task WindowsAudioSource_SetRepeatModeAsync(bool nullCurrentSession, RepeatMode repeatMode, MediaPlaybackAutoRepeatMode expectedRepeatMode)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);


            await _audioSource.ActivateAsync();
            await _audioSource.SetRepeatModeAsync(repeatMode);

            session.Verify(mock => mock.TryChangeAutoRepeatModeAsync(
                It.Is<MediaPlaybackAutoRepeatMode>(actualRepeatMode => expectedRepeatMode == actualRepeatMode)),
                Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_SetShuffleAsync(bool nullCurrentSession, bool expectedShuffle)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.SetShuffleAsync(expectedShuffle);

            session.Verify(mock => mock.TryChangeShuffleActiveAsync(
                It.Is<bool>(actualShuffle => expectedShuffle == actualShuffle)),
                Times.Once().When(!nullCurrentSession));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_SetVolumeAsync(bool nullCurrentSession)
        {
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();
            await _audioSource.SetVolumeAsync(42);
        }
        #endregion Controls

        // TODO: Settings tests:
        // - Music sessions only setting changed:
        //      - Enabled => see OnSessionsChanged test cases
        //      - Disabled => see OnCurrentSessionChanged test cases
        // - Session disallow list setting changed:
        //      - Non-empty => see OnSessionsChanged test cases
        //          - If any empty values/whitespace exist => they're removed and SettingChanged event raised
        //      - Empty => see OnCurrentSessionChanged test cases
        #region Settings
        [Fact]
        public void WindowsAudioSource_CurrentSessionSource()
        {
            Assert.False(true, "Implement Me!");
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionType()
        {
            Assert.False(true, "Implement Me!");
        }

        [Fact]
        public void WindowsAudioSource_SessionSourceDisallowList()
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion Settings

        // TODO: Session manager state change tests:
        // - Current session changed:
        //      - Session set (non-null):
        //          - Current session not allowed based on user settings => nothing happens
        //          - Current session events subscribed
        //          - CurrentSessionSource setting updated
        //          - Playback info updated:
        //              - IsPlayingChanged event raised
        //              - ShuffleChanged event raised
        //              - RepeatModeChanged event raised
        //              - CurrentSessionType setting updated
        //              - CurrentSessionCapabilities setting updated
        //          - Timeline properties updated:
        //              - TrackProgressChanged event raised
        //                  - IsPlaybackPositionEnabled => timeline position used
        //                  - !IsPlaybackPositionEnabled => reset to zero
        //          - Media properties updated:
        //              - TrackInfoChanged event raised
        //                  - IsPlaybackPositionEnabled => timeline end time used
        //                  - !IsPlaybackPositionEnabled => set to zero
        //      - Session set (null):
        //              - Current session events unsubscribed
        //              - CurrentSessionSource setting cleared
        //          - Playback info reset:
        //              - IsPlayingChanged event raised with value of false
        //              - ShuffleChanged event raised with value of false
        //              - RepeatModeChanged event raised with value of off
        //              - CurrentSessionType setting cleared
        //              - CurrentSessionCapabilities setting cleared
        //          - Timeline properties reset:
        //              - TrackProgressChanged event raised with value of zero
        //          - Media properties reset:
        //              - TrackInfoChanged event raised with empty values and null art
        // - Sessions changed:
        //      - Neither music sessions only or session disallow list settings set
        //          - Nothing happens
        //      - Either music sessions only or session disallow list settings set
        //          - No valid session found:
        //              - Current session events unsubscribed
        //              - CurrentSessionSource setting cleared
        //              - Playback info reset:
        //                  - IsPlayingChanged event raised with value of false
        //                  - ShuffleChanged event raised with value of false
        //                  - RepeatModeChanged event raised with value of off
        //                  - CurrentSessionType setting cleared
        //                  - CurrentSessionCapabilities setting cleared
        //              - Timeline properties reset:
        //                  - TrackProgressChanged event raised with value of zero
        //              - Media properties reset:
        //                  - TrackInfoChanged event raised with empty values and null art
        //          - Valid session found:
        //              - Current session not allowed based on user settings => nothing happens
        //              - Current session events subscribed
        //              - CurrentSessionSource setting updated
        //              - Playback info updated:
        //                  - IsPlayingChanged event raised
        //                  - ShuffleChanged event raised
        //                  - RepeatModeChanged event raised
        //                  - CurrentSessionType setting updated
        //                  - CurrentSessionCapabilities setting updated
        //              - Timeline properties updated:
        //                  - TrackProgressChanged event raised
        //                      - IsPlaybackPositionEnabled => timeline position used
        //                      - !IsPlaybackPositionEnabled => reset to zero
        //              - Media properties updated:
        //                  - TrackInfoChanged event raised
        //                      - IsPlaybackPositionEnabled => timeline end time used
        //                      - !IsPlaybackPositionEnabled => set to zero
        #region Session Manager State
        [Fact]
        public void WindowsAudioSource_OnCurrentSessionChanged()
        {
            Assert.False(true, "Implement Me!");
        }

        [Fact]
        public void WindowsAudioSource_OnSessionsChanged()
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion Session Manager State

        // TODO: Session state change tests:
        // - Playback info changed:
        //      - Is playing state
        //          - Changed => raise IsPlayingChanged
        //          - Not Changed => nothing
        //      - Shuffle state
        //          - Changed => raise ShuffleChanged
        //          - Not Changed => nothing
        //      - Repeat state
        //          - Changed => raise RepeatModeChanged
        //          - Not Changed => nothing
        //      - CurrentSessionType setting updated
        //      - CurrentSessionCapabilities setting updated
        //      - IsPlaybackPositionEnabled capability changed
        //          - Call OnTimelinePropertiesChanged and OnMediaPropertiesChanged
        // - Timeline properties changed:
        //      - Changed
        //          - IsPlaybackPositionEnabled => timeline position used
        //          - !IsPlaybackPositionEnabled => reset to zero
        //      - Not Changed => nothing
        //      - Changed
        //          - IsPlaybackPositionEnabled => timeline end time used
        //          - !IsPlaybackPositionEnabled => set to zero
        //      - Not Changed => nothing
        // - Media properties changed:
        //      - Raise TrackInfoChanged
        //          - IsPlaybackPositionEnabled => track length == timeline position
        //          - !IsPlaybackPositionEnabled => track length == zero
        #region Session State
        [Theory]
        [InlineData(GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped, GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, false, true, MediaPlaybackAutoRepeatMode.None, RepeatMode.RepeatTrack, null, MediaPlaybackType.Music)]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged(
            GlobalSystemMediaTransportControlsSessionPlaybackStatus initialPlaybackStatus,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus expectedPlaybackStatus,
            bool initialShuffle,
            bool expectedShuffle,
            MediaPlaybackAutoRepeatMode? initialAutoRepeatMode,
            RepeatMode expectedRepeatMode,
            MediaPlaybackType? initialPlaybackType,
            MediaPlaybackType? expectedPlaybackType)
        {
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool expectedIsPlaying = expectedPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            string expectedSessionCapabilities = ComposeExpectedCapabilitiesString(mockPlaybackControls.Object);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialAutoRepeatMode,
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(expectedRepeatMode.ToMediaPlaybackAutoRepeatMode());
            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(expectedShuffle);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(expectedPlaybackType);

            using (var isPlayingChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateIsPlayingChangedVerifier(_audioSource))
            using (var shuffleChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateShuffleChangedVerifier(_audioSource))
            using (var repeatModeChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateRepeatModeChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null);

                isPlayingChangedEventVerifier.Verify(
                    (actualSender, actualIsPlaying) => _audioSource == actualSender && expectedIsPlaying == actualIsPlaying,
                     Times.Once().When(initialIsPlaying != expectedIsPlaying));

                shuffleChangedEventVerifier.Verify(
                    (actualSender, actualShuffle) => _audioSource == actualSender && expectedShuffle == actualShuffle,
                    Times.Once().When(initialIsPlaying != expectedIsPlaying));


                repeatModeChangedEventVerifier.Verify(
                    (actualSender, actualRepeatMode) => _audioSource == actualSender && expectedRepeatMode == actualRepeatMode,
                    Times.Once().When(initialIsPlaying != expectedIsPlaying));

                Assert.Equal(expectedPlaybackType.ToString(), _audioSource.CurrentSessionType);
                Assert.Equal(expectedSessionCapabilities, _audioSource.CurrentSessionCapabilities);
            }
        }

        [Fact]
        public void WindowsAudioSource_OnTimelinePropertiesChanged()
        {
            Assert.False(true, "Implement Me!");
        }

        [Fact]
        public void WindowsAudioSource_OnMediaPropertiesChanged()
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion Session State

        #region Helpers
        private void SetupPlaybackInfoMocks(
            Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus initialPlaybackStatus,
            bool initialShuffle,
            MediaPlaybackAutoRepeatMode? initialAutoRepeatMode,
            MediaPlaybackType? initialPlaybackType)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            string expectedSessionCapabilities = ComposeExpectedCapabilitiesString(mockPlaybackControls.Object);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialAutoRepeatMode,
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);
        }

        private void SetupTimelinePropertiesMocks(
            Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession,
            TimeSpan initialEndTime,
            TimeSpan initialProgress)
        {
            var mockTimelineProperties = CreateTimelinePropertiesMock(
                endTime: initialEndTime,
                position: initialProgress);

            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);
        }

        private void SetupMediaPropertiesMocks(
            Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession,
            string initialTrackTitle,
            string initialAlbumTitle,
            string initialTrackArtist,
            MediaPlaybackType? initialPlaybackType,
            IRandomAccessStreamReference initialThumbnailImageStreamRef)
        {
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackTitle,
                albumTitle: initialAlbumTitle,
                trackArtist: initialTrackArtist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: initialThumbnailImageStreamRef);

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);
        }

        private Mock<IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper> CreatePlaybackControlsMock(
            bool isPlayEnabled,
            bool isPauseEnabled,
            bool isNextEnabled,
            bool isPreviousEnabled,
            bool isPlaybackPositionEnabled,
            bool isShuffleEnabled,
            bool isRepeatEnabled)
        {
            var mockPlaybackControls = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper>();

            // Expected properties
            mockPlaybackControls.SetupGet(mock => mock.IsPlayEnabled).Returns(isPlayEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsPauseEnabled).Returns(isPauseEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsPlayPauseToggleEnabled).Returns(isPlayEnabled || isPauseEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsNextEnabled).Returns(isNextEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsPreviousEnabled).Returns(isPreviousEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(isPlaybackPositionEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsShuffleEnabled).Returns(isShuffleEnabled);
            mockPlaybackControls.SetupGet(mock => mock.IsRepeatEnabled).Returns(isRepeatEnabled);

            // Unused properties
            mockPlaybackControls.SetupGet(mock => mock.IsChannelUpEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsChannelUpEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsChannelDownEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsChannelDownEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsFastForwardEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsFastForwardEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackRateEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackRateEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsRecordEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsRecordEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsRewindEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsRewindEnabled)} use not expected."));
            mockPlaybackControls.SetupGet(mock => mock.IsStopEnabled)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsStopEnabled)} use not expected."));

            return mockPlaybackControls;
        }

        private Mock<IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper> CreatePlaybackInfoMock(
            IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper controls,
            MediaPlaybackAutoRepeatMode? autoRepeatMode,
            bool? isShuffleActive,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus,
            MediaPlaybackType? playbackType)
        {
            var mockPlaybackInfo = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper>();

            // Expected properties
            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns(controls);
            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(autoRepeatMode);
            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(isShuffleActive);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(playbackStatus);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(playbackType);

            // Unused properties
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackRate)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.PlaybackRate)} use not expected."));

            return mockPlaybackInfo;
        }

        private Mock<IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper> CreateTimelinePropertiesMock(
            TimeSpan endTime,
            TimeSpan position)
        {
            var mockTimelineProperties = new Mock<IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper>();

            // Expected properties
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(endTime);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(position);

            // Unused properties
            mockTimelineProperties.SetupGet(mock => mock.LastUpdatedTime)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.LastUpdatedTime)} use not expected."));
            mockTimelineProperties.SetupGet(mock => mock.MaxSeekTime)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.MaxSeekTime)} use not expected."));
            mockTimelineProperties.SetupGet(mock => mock.MinSeekTime)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.MinSeekTime)} use not expected."));
            mockTimelineProperties.SetupGet(mock => mock.StartTime)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.StartTime)} use not expected."));

            return mockTimelineProperties;
        }

        private Mock<IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper> CreateMediaPropertiesMock(
            string trackTitle,
            string albumTitle,
            string trackArtist,
            MediaPlaybackType? playbackType,
            IRandomAccessStreamReference thumbnailImageStreamRef)
        {
            var mockMediaProperties = new Mock<IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper>();

            // Expected properties
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(trackTitle);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(albumTitle);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(trackArtist);
            mockMediaProperties.SetupGet(mock => mock.PlaybackType).Returns(playbackType);
            mockMediaProperties.SetupGet(mock => mock.Thumbnail).Returns(thumbnailImageStreamRef);

            // Unused properties
            mockMediaProperties.SetupGet(mock => mock.AlbumArtist)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.AlbumArtist)} use not expected."));
            mockMediaProperties.SetupGet(mock => mock.AlbumTrackCount)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.AlbumTrackCount)} use not expected."));
            mockMediaProperties.SetupGet(mock => mock.Genres)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.Genres)} use not expected."));
            mockMediaProperties.SetupGet(mock => mock.Subtitle)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.Subtitle)} use not expected."));
            mockMediaProperties.SetupGet(mock => mock.TrackNumber)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.TrackNumber)} use not expected."));

            return mockMediaProperties;
        }

        private string ComposeExpectedCapabilitiesString(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper controls)
        {
            var isPlayPauseCapable = controls.IsPlayEnabled || controls.IsPauseEnabled || controls.IsPlayPauseToggleEnabled;
            var isNextPreviousCapable = controls.IsNextEnabled || controls.IsPreviousEnabled;
            return $"Play/Pause={isPlayPauseCapable}; Next/Previous={isNextPreviousCapable}; Progress={controls.IsPlaybackPositionEnabled}; Shuffle={controls.IsShuffleEnabled}; Repeat={controls.IsRepeatEnabled}";
        }
        #endregion Helpers
    }
}
