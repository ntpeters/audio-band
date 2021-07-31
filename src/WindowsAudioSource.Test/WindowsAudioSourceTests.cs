using AudioBand.AudioSource;
using Moq;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage;
using Windows.Storage.Streams;
using WindowsAudioSource.Extensions;
using WindowsAudioSource.Test.Extensions;
using WindowsAudioSource.Test.Helpers;
using WindowsAudioSource.Wrappers;
using Xunit;
using Xunit.Abstractions;

namespace WindowsAudioSource.Test
{
    // TODO: Write some tests, yo!
    // - Creation => DONE
    // - Name property => DONE
    // - Controls => DONE
    // - Playback info changed => DONE
    // - Timeline properties changed => DONE
    // - Media properties changed => DONE
    // - Session changed
    // - Sessions changed
    // - Music sessions only setting changed
    // - Session disallow list setting changed
    // - Activate
    // - Deacivate
    public class WindowsAudioSourceTests
    {
        #region Setup
        private const string TestInitializationLogHeader = "-----START TEST INITIALIZATION-----";
        private const string TestInitializationLogFooter = "-----END TEST INITIALIZATION-----";
        private const string TestCodeLogHeader = "-----START TEST CODE-----";
        private const string TestCodeLogFooter = "-----END TEST CODE-----";

        private static readonly string TestArtPath1 = Path.GetFullPath("Assets/test_art_1.png");
        private static readonly string TestArtPath2 = Path.GetFullPath("Assets/test_art_2.png");

        private readonly ITestOutputHelper _output;
        private readonly Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory> _mockSessionManagerFactory;
        private readonly Mock<IApiInformationProvider> _mockApiInformationProvider;
        private readonly WindowsAudioSource _audioSource;

        public WindowsAudioSourceTests(ITestOutputHelper output)
        {
            _output = output;
            _mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();

            _mockApiInformationProvider = new Mock<IApiInformationProvider>();
            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(true);

            _audioSource = new WindowsAudioSource(_mockSessionManagerFactory.Object, _mockApiInformationProvider.Object)
            {
                Logger = new AudioSourceTestLogger(output)
            };
        }
        #endregion Setup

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
            var timelineProperties = CreateTimelinePropertiesMock(endTime: TimeSpan.FromMinutes(1), position: TimeSpan.FromSeconds(10));
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            session.Setup(mock => mock.GetPlaybackInfo()).Returns(playbackInfo.Object);
            session.Setup(mock => mock.GetTimelineProperties()).Returns(timelineProperties.Object);
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var eventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                // Act
                await _audioSource.SetPlaybackProgressAsync(expectedProgress);

                // Assert
                session.Verify(mock => mock.TryChangePlaybackPositionAsync(
                    It.Is<long>(actualProgressTicks => expectedProgress.Ticks == actualProgressTicks)),
                    Times.Once().When(!nullCurrentSession && isPlaybackPositionEnabled));

                eventVerifier.Verify(
                    (actualSender, actualProgress) => _audioSource == actualSender && TimeSpan.Zero == actualProgress,
                    Times.Once().When(!nullCurrentSession && !isPlaybackPositionEnabled));
            }
        }

        [Theory]
        [InlineData(60, 60, false)]
        [InlineData(60, 61, false)]
        [InlineData(60, -1, false)]
        [InlineData(60, 60, true)]
        [InlineData(60, 61, true)]
        [InlineData(60, -1, true)]
        public async Task WindowsAudioSource_SetPlaybackProgressAsync_WithInvalidProgress_ProgressReverted(int endTimeSeconds, int newProgressSeconds, bool nullCurrentSession)
        {
            // Arrange
            bool isNewProgressValid = newProgressSeconds > 0 && newProgressSeconds <= endTimeSeconds;
            var initialProgress = TimeSpan.FromSeconds(endTimeSeconds / 2);
            var newProgress = TimeSpan.FromSeconds(newProgressSeconds);
            var expectedProgress = isNewProgressValid ? newProgress : initialProgress;
            var controls = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper>();
            controls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(true);
            var playbackInfo = new Mock<IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper>();
            playbackInfo.SetupGet(mock => mock.Controls).Returns(controls.Object);
            var timelineProperties = CreateTimelinePropertiesMock(endTime: TimeSpan.FromSeconds(endTimeSeconds), position: initialProgress);
            var session = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            session.Setup(mock => mock.GetPlaybackInfo()).Returns(playbackInfo.Object);
            session.Setup(mock => mock.GetTimelineProperties()).Returns(timelineProperties.Object);
            var sessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            if (!nullCurrentSession)
            {
                sessionManager.Setup(mock => mock.GetCurrentSession()).Returns(session.Object);
            }

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(sessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var eventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                // Act
                await _audioSource.SetPlaybackProgressAsync(newProgress);

                // Assert
                session.Verify(mock => mock.TryChangePlaybackPositionAsync(
                    It.Is<long>(actualProgressTicks => expectedProgress.Ticks == actualProgressTicks)),
                    Times.Once().When(!nullCurrentSession && isNewProgressValid));

                eventVerifier.Verify(
                    (actualSender, actualProgress) => _audioSource == actualSender && expectedProgress == actualProgress,
                    Times.Once().When(!nullCurrentSession && !isNewProgressValid));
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
        [Theory]
        [InlineData(true, true, true, true, true)]
        [InlineData(true, false, true, true, true)]
        [InlineData(true, true, false, true, true)]
        [InlineData(true, true, true, false, true)]
        [InlineData(true, true, true, true, false)]
        [InlineData(true, false, false, true, true)]
        [InlineData(true, false, true, false, true)]
        [InlineData(true, false, true, true, false)]
        [InlineData(true, true, false, false, true)]
        [InlineData(true, true, false, true, false)]
        [InlineData(true, true, true, false, false)]
        [InlineData(false, true, true, true, true)]
        [InlineData(false, false, true, true, true)]
        [InlineData(false, true, false, true, true)]
        [InlineData(false, true, true, false, true)]
        [InlineData(false, true, true, true, false)]
        [InlineData(false, false, false, true, true)]
        [InlineData(false, false, true, false, true)]
        [InlineData(false, false, true, true, false)]
        [InlineData(false, true, false, false, true)]
        [InlineData(false, true, false, true, false)]
        [InlineData(false, true, true, false, false)]
        [InlineData(false, true, false, false, false)]
        [InlineData(false, false, true, false, false)]
        [InlineData(false, false, false, true, false)]
        [InlineData(false, false, false, false, true)]
        [InlineData(true, false, false, false, false)]
        [InlineData(true, true, false, false, false)]
        [InlineData(true, false, true, false, false)]
        [InlineData(true, false, false, true, false)]
        [InlineData(true, false, false, false, true)]
        [InlineData(false, false, false, false, false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged(bool nullSender, bool nullCurrentSession, bool musicSessionsOnly, bool sessionSourceOnDisallowList, bool newSessionIsCurrentSession)
        {
            // Setup initial session
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            bool initialIsPlaying = false;
            bool initialShuffle = false;
            RepeatMode initialRepeatMode = RepeatMode.Off;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped,
                playbackType: MediaPlaybackType.Unknown);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Unknown,
                thumbnailImageStreamRef: null
                );

            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns("InitialSession");

            // Setup new session
            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = musicSessionsOnly ? MediaPlaybackType.Video : MediaPlaybackType.Music;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: true,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(0);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null
                );
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            var newSessionSource = "NewSession";
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            // Setup sessions and expectations based on test parameters
            TimeSpan expectedPosition = newPosition;
            TrackInfoChangedEventArgs expectedTrackInfo = newTrackInfo;
            bool expectedIsPlaying = true;
            bool expectedShuffle = true;
            bool expectInitialSessionNull = musicSessionsOnly || (newSessionIsCurrentSession && nullCurrentSession);
            bool expectNewSessionRejected = (musicSessionsOnly || sessionSourceOnDisallowList) && !nullCurrentSession;
            bool expectSessionStateEventsRaised = !nullSender && !newSessionIsCurrentSession && !expectNewSessionRejected && ((expectInitialSessionNull != nullCurrentSession) || (!expectInitialSessionNull && !nullCurrentSession));
            RepeatMode expectedRepeatMode = newRepeatMode;
            if (nullCurrentSession)
            {
                mockNewSession = null;
                expectedPosition = TimeSpan.Zero;
                expectedTrackInfo = new TrackInfoChangedEventArgs();
                expectedIsPlaying = false;
                expectedShuffle = false;
                expectedRepeatMode = RepeatMode.Off;
                if (newSessionIsCurrentSession)
                {
                    mockInitialSession = null;
                }
            }
            else if (newSessionIsCurrentSession)
            {
                mockNewSession = mockInitialSession;
                expectedPosition = initialPosition;
                expectedTrackInfo = initialTrackInfo;
                expectedIsPlaying = false;
                expectedShuffle = false;
                expectedRepeatMode = initialRepeatMode;
            }

            // Setup session manager
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession?.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);
            var expectedSessionManager = nullSender ? null : mockSessionManager.Object;

            // Setup settings
            _audioSource.MusicSessionsOnly = musicSessionsOnly;
            if (sessionSourceOnDisallowList)
            {
                _audioSource.SessionSourceDisallowList = newSessionSource;
            }

            var initialSettingsChanged = new SettingChangedEventExpectation(
                currentSessionSourceChangedInvocations: Times.Once().When(!expectInitialSessionNull),
                currentSessionTypeChangedInvocations: Times.Once().When(!expectInitialSessionNull),
                currentSessionCapabilitiesChangedInvocations: Times.Once().When(!expectInitialSessionNull));

            // Initial audio source activation
            _output.WriteLine(TestInitializationLogHeader);
            VerifyPlaybackInfoEvents(
                async () =>
                {
                    using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
                    using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
                    {
                        await _audioSource.ActivateAsync();

                        trackProgressChangedEventVerifier.WaitAndVerify(
                            expectedSender: _audioSource,
                            expectedArgs: expectedPosition,
                            Times.Once().When(!expectInitialSessionNull));

                        trackInfoChangedEventVerifier.WaitAndVerify(
                            expectedSender: _audioSource,
                            expectedArgs: initialTrackInfo,
                            Times.Once().When(!expectInitialSessionNull),
                            new LambdaEqualityComparer<TrackInfoChangedEventArgs>(IsTrackInfoEqual));
                    }
                },
                isPlayingChangedShouldRaise: !expectInitialSessionNull && initialIsPlaying,
                shuffleChangedShouldRaise: !expectInitialSessionNull && initialShuffle,
                repeatModeChangedShouldRaise: !expectInitialSessionNull && initialRepeatMode != RepeatMode.Off,
                expectedIsPlaying: initialIsPlaying,
                expectedShuffle: initialShuffle,
                expectedRepeatMode: initialRepeatMode,
                initialSettingsChanged);
            _output.WriteLine(TestInitializationLogFooter);

            // Return the new session from the session manager
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession?.Object);

            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionSourceChangedInvocations: Times.Once().When(expectSessionStateEventsRaised),
                currentSessionTypeChangedInvocations: Times.Once().When(expectSessionStateEventsRaised),
                currentSessionCapabilitiesChangedInvocations: Times.Once().When(expectSessionStateEventsRaised));

            _output.WriteLine(TestCodeLogHeader);
            VerifyPlaybackInfoEvents(
                () =>
                {
                    
                    using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
                    using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
                    {
                        mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, expectedSessionManager, (CurrentSessionChangedEventArgs)null);

                        trackProgressChangedEventVerifier.WaitAndVerify(
                            expectedSender: _audioSource,
                            expectedArgs: expectedPosition,
                            Times.Once().When(initialPosition != expectedPosition && expectSessionStateEventsRaised));

                        trackInfoChangedEventVerifier.WaitAndVerify(
                            expectedSender: _audioSource,
                            expectedArgs: expectedTrackInfo,
                            Times.Once().When(expectSessionStateEventsRaised),
                            new LambdaEqualityComparer<TrackInfoChangedEventArgs>(IsTrackInfoEqual));
                    }
                },
                isPlayingChangedShouldRaise: initialIsPlaying != expectedIsPlaying && expectSessionStateEventsRaised,
                shuffleChangedShouldRaise: initialShuffle != expectedShuffle && expectSessionStateEventsRaised,
                repeatModeChangedShouldRaise: initialRepeatMode != expectedRepeatMode && expectSessionStateEventsRaised,
                expectedIsPlaying: expectedIsPlaying,
                expectedShuffle: expectedShuffle,
                expectedRepeatMode: expectedRepeatMode,
                expectedSettingsChanged);
            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public void WindowsAudioSource_OnSessionsChanged()
        {
            Assert.False(true, "Implement Me!");
        }
        #endregion Session Manager State

        #region Session State - Playback Info Changed
        [Theory]
        [MemberData(nameof(IsPlayingChangedTestCases))]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_IsPlayingChanged(
            GlobalSystemMediaTransportControlsSessionPlaybackStatus initialPlaybackStatus,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus expectedPlaybackStatus)
        {
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool expectedIsPlaying = expectedPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: initialPlaybackStatus,
                playbackType: MediaPlaybackType.Music);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(expectedPlaybackStatus);

            var expectedSettingsChanged = new SettingChangedEventExpectation();

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: initialIsPlaying != expectedIsPlaying,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                expectedIsPlaying,
                false,
                RepeatMode.Off,
                expectedSettingsChanged);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        [InlineData(null, true)]
        [InlineData(null, false)]
        [InlineData(true, null)]
        [InlineData(false, null)]
        [InlineData(null, null)]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_ShuffleChanged(bool? initialShuffle, bool? expectedShuffle)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: initialShuffle,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(expectedShuffle);

            var expectedSettingsChanged = new SettingChangedEventExpectation();

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise:false,
                shuffleChangedShouldRaise: (initialShuffle ?? false) != (expectedShuffle ?? false),
                repeatModeChangedShouldRaise: false,
                true,
                expectedShuffle ?? false,
                RepeatMode.Off,
                expectedSettingsChanged);
        }

        [Theory]
        [MemberData(nameof(RepeatModeChangedTestCases))]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_RepeatModeChanged(MediaPlaybackAutoRepeatMode? initialRepeatMode, MediaPlaybackAutoRepeatMode? expectedRepeatMode)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(expectedRepeatMode);

            var expectedSettingsChanged = new SettingChangedEventExpectation();

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: initialRepeatMode.ToRepeatMode() != expectedRepeatMode.ToRepeatMode(),
                true,
                false,
                expectedRepeatMode.ToRepeatMode(),
                expectedSettingsChanged);
        }

        [Theory]
        [MemberData(nameof(MediaPlaybackTypeChangedTestCases))]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_CurrentSessionTypeSettingChanged(MediaPlaybackType? initialPlaybackType, MediaPlaybackType? expectedPlaybackType)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: initialPlaybackType);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(expectedPlaybackType);

            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionTypeChangedInvocations: Times.Once().When(initialPlaybackType != expectedPlaybackType));

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise:false,
                true,
                false,
                RepeatMode.Off,
                expectedSettingsChanged);

            Assert.Equal(expectedPlaybackType.ToString(), _audioSource.CurrentSessionType);
        }

        [Theory]
        [InlineData(true, true, true, true)]
        [InlineData(true, false, true, true)]
        [InlineData(true, true, false, true)]
        [InlineData(true, true, true, false)]
        [InlineData(true, false, false, true)]
        [InlineData(true, true, false, false)]
        [InlineData(true, false, true, false)]
        [InlineData(true, false, false, false)]
        [InlineData(false, true, true, true)]
        [InlineData(false, false, true, true)]
        [InlineData(false, true, false, true)]
        [InlineData(false, true, true, false)]
        [InlineData(false, false, false, true)]
        [InlineData(false, true, false, false)]
        [InlineData(false, false, true, false)]
        [InlineData(false, false, false, false)]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_CurrentSessionCapabilitiesSettingChanged(bool isPlayPauseCapable, bool isNextPreviousCapable, bool isShuffleCapable, bool isRepeatCapable)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);
            string initialSessionCapabilitiesSetting = ComposeExpectedCapabilitiesString(mockPlaybackControls.Object);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackControls.SetupGet(mock => mock.IsPlayEnabled).Returns(isPlayPauseCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsNextEnabled).Returns(isNextPreviousCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsShuffleEnabled).Returns(isShuffleCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsRepeatEnabled).Returns(isRepeatCapable);

            string expectedSessionCapabilitiesSetting = ComposeExpectedCapabilitiesString(mockPlaybackControls.Object);
            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionCapabilitiesChangedInvocations: Times.Once().When(initialSessionCapabilitiesSetting != expectedSessionCapabilitiesSetting));

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                true,
                false,
                RepeatMode.Off,
                expectedSettingsChanged);

            Assert.Equal(expectedSessionCapabilitiesSetting, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_AllEventsRaised()
        {
            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var expectedPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = false;
            bool expectedShuffle = true;
            MediaPlaybackAutoRepeatMode? initialRepeatMode = MediaPlaybackAutoRepeatMode.None;
            MediaPlaybackAutoRepeatMode? expectedRepeatMode = MediaPlaybackAutoRepeatMode.Track;
            var initialPlaybackType = MediaPlaybackType.Unknown;
            var expectedPlaybackType = MediaPlaybackType.Music;
            var expectedIsPlayEnabled = false;

            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool expectedIsPlaying = expectedPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode,
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(expectedRepeatMode);
            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(expectedShuffle);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(expectedPlaybackStatus);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(expectedPlaybackType);
            mockPlaybackControls.SetupGet(mock => mock.IsPlayEnabled).Returns(expectedIsPlayEnabled);

            string expectedSessionCapabilities = ComposeExpectedCapabilitiesString(mockPlaybackControls.Object);
            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionTypeChangedInvocations: Times.Once(),
                currentSessionCapabilitiesChangedInvocations: Times.Once());

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: true,
                shuffleChangedShouldRaise: true,
                repeatModeChangedShouldRaise: true,
                expectedIsPlaying,
                expectedShuffle,
                expectedRepeatMode.ToRepeatMode(),
                expectedSettingsChanged);

            Assert.Equal(expectedPlaybackType.ToString(), _audioSource.CurrentSessionType);
            Assert.Equal(expectedSessionCapabilities, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_NullPlaybackInfo_AllEventsRaised()
        {
            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            bool expectedShuffle = false;
            MediaPlaybackAutoRepeatMode? initialRepeatMode = MediaPlaybackAutoRepeatMode.Track;
            MediaPlaybackAutoRepeatMode? expectedRepeatMode = null;
            var initialPlaybackType = MediaPlaybackType.Music;

            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool expectedIsPlaying = false;

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode,
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);

            string expectedPlaybackType = string.Empty;
            string expectedSessionCapabilities = string.Empty;
            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionTypeChangedInvocations: Times.Once(),
                currentSessionCapabilitiesChangedInvocations: Times.Once());

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: true,
                shuffleChangedShouldRaise: true,
                repeatModeChangedShouldRaise: true,
                expectedIsPlaying,
                expectedShuffle,
                expectedRepeatMode.ToRepeatMode(),
                expectedSettingsChanged);

            Assert.Equal(expectedPlaybackType, _audioSource.CurrentSessionType);
            Assert.Equal(expectedSessionCapabilities, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_NullPlaybackControls_CurrentSessionCapabilitiesSettingChangedEventRaised()
        {
            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            MediaPlaybackAutoRepeatMode? initialRepeatMode = MediaPlaybackAutoRepeatMode.Track;
            var initialPlaybackType = MediaPlaybackType.Music;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: true,
                isPlaybackPositionEnabled: false,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode,
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);

            string expectedPlaybackType = string.Empty;
            string expectedSessionCapabilities = string.Empty;
            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionCapabilitiesChangedInvocations: Times.Once());

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                initialIsPlaying,
                initialShuffle,
                initialRepeatMode.ToRepeatMode(),
                expectedSettingsChanged);

            Assert.Equal(expectedSessionCapabilities, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_NullSender_NoEventsRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            string expectedPlaybackType = string.Empty;
            string expectedSessionCapabilities = string.Empty;
            var expectedSettingsChanged = new SettingChangedEventExpectation();

            VerifyPlaybackInfoEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                false,
                false,
                RepeatMode.Off,
                expectedSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_SenderIsNotCurrentSession_NoEventsRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            string expectedPlaybackType = string.Empty;
            string expectedSessionCapabilities = string.Empty;
            var expectedSettingsChanged = new SettingChangedEventExpectation();

            VerifyPlaybackInfoEvents(
                () => mockCurrentSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSenderSession.Object, (PlaybackInfoChangedEventArgs)null),
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                false,
                false,
                RepeatMode.Off,
                expectedSettingsChanged);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_PlaybackPositionEnabledChanged_TrackProgressChangedAndTrackInfoChangedEventsRaised(bool initialIsPlaybackPositionEnabled, bool newIsPlaybackPositionEnabled)
        {
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: initialIsPlaybackPositionEnabled,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped,
                playbackType: MediaPlaybackType.Music);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: null
                );

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newIsPlaybackPositionEnabled);

            var expectedPosition = initialPosition;
            if (!newIsPlaybackPositionEnabled)
            {
                initialTrackInfo.TrackLength = TimeSpan.Zero;
                expectedPosition = TimeSpan.Zero;
            }

            var expectedSettingsChanged = new SettingChangedEventExpectation(
                currentSessionCapabilitiesChangedInvocations: Times.Once().When(initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled));

            VerifyPlaybackInfoEvents(
                () =>
                {
                    using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
                    using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
                    {
                        mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null);

                        // These two events should only be raised when the playback position capability has changed
                        trackProgressChangedEventVerifier.WaitAndVerify(
                            (actualSender, actualPosition) => _audioSource == actualSender && expectedPosition == actualPosition,
                             Times.Once().When((initialPosition != expectedPosition || newIsPlaybackPositionEnabled) && initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled));

                        trackInfoChangedEventVerifier.WaitAndVerify(
                            (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo),
                             Times.Once().When(initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled));
                    }
                },
                isPlayingChangedShouldRaise: false,
                shuffleChangedShouldRaise: false,
                repeatModeChangedShouldRaise: false,
                expectedIsPlaying: false,
                expectedShuffle: false,
                expectedRepeatMode: RepeatMode.Off,
                expectedSettingsChanged);
        }

        #endregion Session State - Playback Info Changed

        #region Session State - Timeline Properties Changed
        [Theory]
        [MemberData(nameof(TimelinePropertiesChangedTestCases))]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged(TimeSpan initialPosition, TimeSpan newPosition, bool initialPlaybackPositionEnabled, bool newPlaybackPositionEnabled)
        {
            // The position should always be zero if the session is not playback position capable
            var expectedInitialPosition = initialPlaybackPositionEnabled ? initialPosition : TimeSpan.Zero;
            var expectedNewPosition = newPlaybackPositionEnabled ? newPosition : TimeSpan.Zero;

            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: initialPlaybackPositionEnabled,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockTimelineProperties = CreateTimelinePropertiesMock(position: initialPosition);

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender && expectedInitialPosition == actualPosition,
                     Times.Once().When(expectedInitialPosition != TimeSpan.Zero));
            }

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newPlaybackPositionEnabled);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(newPosition);

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null);
                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender && expectedNewPosition == actualPosition,
                     Times.Once().When(expectedInitialPosition != expectedNewPosition));
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_NullPlaybackInfo_EventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockTimelineProperties = CreateTimelinePropertiesMock(position: TimeSpan.Zero);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);

            var expectedPosition = TimeSpan.FromSeconds(1);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(expectedPosition);

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null);

                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender && expectedPosition == actualPosition,
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_NullPlaybackControls_EventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockTimelineProperties = CreateTimelinePropertiesMock(position: TimeSpan.Zero);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);

            var expectedPosition = TimeSpan.FromSeconds(1);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(expectedPosition);

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null);

                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender && expectedPosition == actualPosition,
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_NullTimelineProperties_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var expectedPosition = TimeSpan.FromSeconds(1);
            var mockTimelineProperties = CreateTimelinePropertiesMock(position: expectedPosition);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns((IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper)null);

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null);

                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender,
                     Times.Never);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_NullSender_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (TimelinePropertiesChangedEventArgs)null);

                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender,
                     Times.Never);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_SenderIsNotCurrentSession_NoEventRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            {
                mockCurrentSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSenderSession.Object, (TimelinePropertiesChangedEventArgs)null);

                trackProgressChangedEventVerifier.Verify(
                    (actualSender, actualPosition) => _audioSource == actualSender,
                     Times.Never);
            }
        }
        #endregion Session State - Timeline Properties Changed

        #region Session State - Media Properties Changed
        [Theory]
        [MemberData(nameof(MediaPropertiesChangedTestCases))]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged(TrackInfoChangedEventArgs initialTrackInfo, TrackInfoChangedEventArgs newTrackInfo, string initialAlbumArtPath, string newAlbumArtPath, bool initialPlaybackPositionEnabled, bool newPlaybackPositionEnabled)
        {
            // The track length should always be zero if the session is not playback position capable
            initialTrackInfo.TrackLength = initialPlaybackPositionEnabled ? initialTrackInfo.TrackLength : TimeSpan.Zero;
            newTrackInfo.TrackLength = newPlaybackPositionEnabled ? newTrackInfo.TrackLength : TimeSpan.Zero;

            IRandomAccessStreamReference initialAlbumArtStream = null;
            if (!string.IsNullOrWhiteSpace(initialAlbumArtPath))
            {
                initialAlbumArtStream = await StorageFile.GetFileFromPathAsync(initialAlbumArtPath);
                initialTrackInfo.AlbumArt = Image.FromFile(initialAlbumArtPath);
            }

            IRandomAccessStreamReference newAlbumArtStream = null;
            if (!string.IsNullOrWhiteSpace(newAlbumArtPath))
            {
                newAlbumArtStream = await StorageFile.GetFileFromPathAsync(newAlbumArtPath);
                newTrackInfo.AlbumArt = Image.FromFile(newAlbumArtPath);
            }

            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: initialPlaybackPositionEnabled,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: TimeSpan.Zero);

            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: initialAlbumArtStream
                );

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo));
            }

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newPlaybackPositionEnabled);
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);
            mockMediaProperties.SetupGet(mock => mock.Thumbnail).Returns(newAlbumArtStream);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(newTrackInfo, actualTrackInfo),
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullPlaybackInfo_EventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: TimeSpan.Zero);
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: null
                );

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo));
            }

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);

            var newTrackInfo = CreateNewTestTrackInfo();
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(newTrackInfo, actualTrackInfo),
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullPlaybackControls_EventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: TimeSpan.Zero);
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: null
                );

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo));
            }

            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);

            var newTrackInfo = CreateNewTestTrackInfo();
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(newTrackInfo, actualTrackInfo),
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullTimelineProperties_EventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: TimeSpan.Zero);
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: null
                );

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo));
            }

            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns((IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper)null);

            var newTrackInfo = CreateNewTestTrackInfo();
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(newTrackInfo, actualTrackInfo),
                     Times.Once);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullMediaProperties_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                playbackType: MediaPlaybackType.Music);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var mockTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: TimeSpan.Zero);
            var mockMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: MediaPlaybackType.Music,
                thumbnailImageStreamRef: null
                );

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockMediaProperties.Object).AsAsyncOperation());
            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockTimelineProperties.Object);
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                await _audioSource.ActivateAsync();
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender && IsTrackInfoEqual(initialTrackInfo, actualTrackInfo));
            }

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult((IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper)null).AsAsyncOperation());

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender,
                     Times.Never);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullSender_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockSession.Raise(mock => mock.MediaPropertiesChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender,
                     Times.Never);
            }
        }

        [Fact]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_SenderIsNotCurrentSession_NoEventRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            await _audioSource.ActivateAsync();

            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            {
                mockCurrentSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSenderSession.Object, (MediaPropertiesChangedEventArgs)null);
                trackInfoChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualTrackInfo) => _audioSource == actualSender,
                     Times.Never);
            }
        }
        #endregion Session State - Media Properties Changed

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
                isPlayPauseToggleEnabled: false,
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

        private static Mock<IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper> CreatePlaybackControlsMock(
            bool isPlayEnabled,
            bool isPauseEnabled,
            bool isPlayPauseToggleEnabled,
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
            mockPlaybackControls.SetupGet(mock => mock.IsPlayPauseToggleEnabled).Returns(isPlayPauseToggleEnabled);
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
            TimeSpan? endTime = null,
            TimeSpan? position = null)
        {
            var mockTimelineProperties = new Mock<IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper>();

            // Expected properties
            if (endTime.HasValue)
            {
                mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(endTime.Value);
            }
            else
            {
                mockTimelineProperties.SetupGet(mock => mock.EndTime)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.EndTime)} use not expected."));
            }

            if (position.HasValue)
            {
                mockTimelineProperties.SetupGet(mock => mock.Position).Returns(position.Value);
            }
            else
            {
                mockTimelineProperties.SetupGet(mock => mock.Position)
                .Throws(new NotSupportedException($"Property {nameof(IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.Position)} use not expected."));
            }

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

        private void VerifyPlaybackInfoEvents(
            Action testCode,
            bool isPlayingChangedShouldRaise,
            bool shuffleChangedShouldRaise,
            bool repeatModeChangedShouldRaise,
            bool expectedIsPlaying,
            bool expectedShuffle,
            RepeatMode expectedRepeatMode,
            SettingChangedEventExpectation expectedSettingChangedEvents)
        {
            using (var isPlayingChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateIsPlayingChangedVerifier(_audioSource))
            using (var shuffleChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateShuffleChangedVerifier(_audioSource))
            using (var repeatModeChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateRepeatModeChangedVerifier(_audioSource))
            using (var settingChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateSettingChangedVerifier(_audioSource))
            {
                testCode();

                isPlayingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: expectedIsPlaying,
                    Times.Once().When(isPlayingChangedShouldRaise));

                shuffleChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: expectedShuffle,
                    Times.Once().When(shuffleChangedShouldRaise));


                repeatModeChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: expectedRepeatMode,
                    Times.Once().When(repeatModeChangedShouldRaise));

                if (expectedSettingChangedEvents != null)
                {
                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: new SettingChangedEventArgs(expectedSettingChangedEvents.CurrentSessionSource.SettingName),
                        expectedSettingChangedEvents.CurrentSessionSource.ExpectedInvocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName),
                        userContext: expectedSettingChangedEvents.CurrentSessionSource.SettingName);

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: new SettingChangedEventArgs(expectedSettingChangedEvents.SessionSourceDisallowList.SettingName),
                        expectedSettingChangedEvents.SessionSourceDisallowList.ExpectedInvocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: new SettingChangedEventArgs(expectedSettingChangedEvents.CurrentSessionType.SettingName),
                        expectedSettingChangedEvents.CurrentSessionType.ExpectedInvocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: new SettingChangedEventArgs(expectedSettingChangedEvents.MusicSessionsOnly.SettingName),
                        expectedSettingChangedEvents.MusicSessionsOnly.ExpectedInvocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: new SettingChangedEventArgs(expectedSettingChangedEvents.CurrentSessionCapabilities.SettingName),
                        expectedSettingChangedEvents.CurrentSessionCapabilities.ExpectedInvocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    // Expect no other settings changed events to be raised
                    settingChangedEventVerifier.WaitAndVerify(
                        (actualSender, actualSettingChangedArgs) =>
                            _audioSource == actualSender &&
                            expectedSettingChangedEvents.CurrentSessionSource.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.SessionSourceDisallowList.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.CurrentSessionType.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.MusicSessionsOnly.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.CurrentSessionCapabilities.SettingName != actualSettingChangedArgs.SettingName,
                        Times.Never,
                        userContext: "Unexpected settings changed");
                }
                else
                {
                    // Expect no settings changed events to be raised
                    settingChangedEventVerifier.WaitAndVerify(
                        (actualSender, actualSettingChangedArgs) => true,
                        Times.Never,
                        userContext: "Expected no settings to change");
                }
            }
        }

        private bool IsTrackInfoEqual(TrackInfoChangedEventArgs expectedTrackInfo, TrackInfoChangedEventArgs actualTrackInfo)
        {
            if (expectedTrackInfo == null && actualTrackInfo == null)
            {
                return true;
            }

            if ((expectedTrackInfo == null && actualTrackInfo != null) || (expectedTrackInfo != null && actualTrackInfo == null))
            {
                return false;
            }

            if (expectedTrackInfo.TrackName != actualTrackInfo.TrackName)
            {
                return false;
            }

            if (expectedTrackInfo.Album != actualTrackInfo.Album)
            {
                return false;
            }

            if (expectedTrackInfo.Artist != actualTrackInfo.Artist)
            {
                return false;
            }

            if (expectedTrackInfo.TrackLength != actualTrackInfo.TrackLength)
            {
                return false;
            }

            byte[] expectedAlbumArtBytes;
            byte[] actualAlbumArtBytes;
            try
            {
                expectedAlbumArtBytes = expectedTrackInfo.AlbumArt.GetBytes();
                actualAlbumArtBytes = actualTrackInfo.AlbumArt.GetBytes();
            }
            catch (Exception ex)
            {
                _output.WriteLine($"Failed to get album art bytes to compare: {ex}");
                return false;
            }

            if ((expectedAlbumArtBytes == null && actualAlbumArtBytes != null) || (expectedAlbumArtBytes != null && actualAlbumArtBytes == null))
            {
                return false;
            }

            if (expectedAlbumArtBytes != null && actualAlbumArtBytes != null && !Enumerable.SequenceEqual(expectedAlbumArtBytes, actualAlbumArtBytes))
            {
                return false;
            }

            return true;
        }

        public static TheoryData<GlobalSystemMediaTransportControlsSessionPlaybackStatus, GlobalSystemMediaTransportControlsSessionPlaybackStatus> IsPlayingChangedTestCases()
        {
            var data = new TheoryData<GlobalSystemMediaTransportControlsSessionPlaybackStatus, GlobalSystemMediaTransportControlsSessionPlaybackStatus>();

            var possiblePlaybackStatuses = Enum.GetValues(typeof(GlobalSystemMediaTransportControlsSessionPlaybackStatus)).Cast<GlobalSystemMediaTransportControlsSessionPlaybackStatus>();
            foreach (var initialPlaybackStatus in possiblePlaybackStatuses)
            {
                foreach (var expectedPlaybackStatus in possiblePlaybackStatuses)
                {
                    data.Add(initialPlaybackStatus, expectedPlaybackStatus);
                }
            }

            return data;
        }

        public static TheoryData<MediaPlaybackAutoRepeatMode?, MediaPlaybackAutoRepeatMode?> RepeatModeChangedTestCases()
        {
            var data = new TheoryData<MediaPlaybackAutoRepeatMode?, MediaPlaybackAutoRepeatMode?>();

            var possibleAutoRepeatModes = Enum.GetValues(typeof(MediaPlaybackAutoRepeatMode)).Cast<MediaPlaybackAutoRepeatMode?>().ToList();
            possibleAutoRepeatModes.Add(null);
            foreach(var initialRepeatMode in possibleAutoRepeatModes)
            {
                foreach (var expectedRepeatMode in possibleAutoRepeatModes)
                {
                    data.Add(initialRepeatMode, expectedRepeatMode);
                }
            }

            return data;
        }

        public static TheoryData<MediaPlaybackType?, MediaPlaybackType?> MediaPlaybackTypeChangedTestCases()
        {
            var data = new TheoryData<MediaPlaybackType?, MediaPlaybackType?>();

            var possibleMediaPlaybackTypes = Enum.GetValues(typeof(MediaPlaybackType)).Cast<MediaPlaybackType?>().ToList();
            possibleMediaPlaybackTypes.Add(null);
            foreach (var initialPlaybackType in possibleMediaPlaybackTypes)
            {
                foreach (var expectedPlaybackType in possibleMediaPlaybackTypes)
                {
                    data.Add(initialPlaybackType, expectedPlaybackType);
                }
            }

            return data;
        }

        public static TheoryData<TimeSpan, TimeSpan, bool, bool> TimelinePropertiesChangedTestCases()
        {
            var data = new TheoryData<TimeSpan, TimeSpan, bool, bool>();

            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), true, true);
            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), true, true);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), true, true);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), true, true);

            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), true, false);
            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), true, false);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), true, false);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), true, false);

            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), false, true);
            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), false, true);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), false, true);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), false, true);

            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), false, false);
            data.Add(TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), false, false);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), false, false);
            data.Add(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), false, false);


            return data;
        }

        public static TrackInfoChangedEventArgs CreateInitialTestTrackInfo()
        {
            return new TrackInfoChangedEventArgs
            {
                TrackName = "This is a test",
                Album = "Audio Band's Greatest Hits",
                Artist = "Audio Band",
                TrackLength = TimeSpan.FromMinutes(1),
                AlbumArt = null
            };
        }

        public static TrackInfoChangedEventArgs CreateNewTestTrackInfo()
        {
            return new TrackInfoChangedEventArgs
            {
                TrackName = "This is a test",
                Album = "Audio Band's Greatest Hits",
                Artist = "Audio Band",
                TrackLength = TimeSpan.FromMinutes(1),
                AlbumArt = null
            };
        }

        public static TheoryData<TrackInfoChangedEventArgs, TrackInfoChangedEventArgs, string, string, bool, bool> MediaPropertiesChangedTestCases()
        {
            var data = new TheoryData<TrackInfoChangedEventArgs, TrackInfoChangedEventArgs, string, string, bool, bool>();

            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, true, true);

            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, true, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, true, true);

            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, true, false);

            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, true, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, true, false);

            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, false, true);

            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, false, true);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, false, true);

            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, false, false);

            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, false, false);
            data.Add(CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, false, false);

            return data;
        }
        #endregion Helpers
    }
}
