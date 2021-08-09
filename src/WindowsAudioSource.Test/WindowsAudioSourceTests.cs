using AudioBand.AudioSource;
using Moq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage;
using Windows.Storage.Streams;
using WindowsAudioSource.Extensions;
using WindowsAudioSource.Test.Extensions;
using WindowsAudioSource.Test.Helpers;
using WindowsAudioSource.Test.Helpers.Events;
using WindowsAudioSource.Test.Helpers.Events.Expectations;
using WindowsAudioSource.Test.Helpers.Events.Expectations.PlaybackInfo;
using WindowsAudioSource.Test.Helpers.Events.Expectations.Settings;
using WindowsAudioSource.Wrappers;
using Xunit;
using Xunit.Abstractions;

namespace WindowsAudioSource.Test
{
    public class WindowsAudioSourceTests
    {
        #region Setup
        private const string TestInitLogHeader = "-----START TEST CLASS INIT-----";
        private const string TestInitLogFooter = "-----END TEST CLASS INIT-----";
        private const string TestSetupLogHeader = "-----START TEST SETUP-----";
        private const string TestSetupLogFooter = "-----END TEST SETUP-----";
        private const string TestAudioSourceActivationLogHeader = "-----START AUDIO SOURCE ACTIVATION-----";
        private const string TestAudioSourceActivationLogFooter = "-----END AUDIO SOURCE ACTIVATION-----";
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
            output.WriteLine(TestInitLogHeader);

            _output = output;
            _mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();

            _mockApiInformationProvider = new Mock<IApiInformationProvider>();
            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(true);

            _audioSource = new WindowsAudioSource(_mockSessionManagerFactory.Object, _mockApiInformationProvider.Object)
            {
                Logger = new AudioSourceTestLogger(output)
            };

            output.WriteLine(TestInitLogFooter);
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

        #region ActivateAsync
        [Fact]
        public async Task WindowsAudioSource_ActivateAsync_WithValidApiVersionAndSessionManager_AllEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };
            _output.WriteLine(TestSetupLogFooter);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            // Verify session manager event subscriptions
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);
        }

        [Fact]
        public async Task WindowsAudioSource_ActivateAsync_WithUnsupportedApiContract_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(false);

            await VerifyAllEventsAsync(async () =>
            {
                await _audioSource.ActivateAsync();
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);

            _mockSessionManagerFactory.Verify(mock => mock.GetInstanceAsync(), Times.Never);
        }

        [Fact]
        public async Task WindowsAudioSource_ActivateAsync_WithNullSessionManager_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync())
                .ReturnsAsync((IGlobalSystemMediaTransportControlsSessionManagerWrapper)null);

            await VerifyAllEventsAsync(async () =>
            {
                await _audioSource.ActivateAsync();
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);

            _mockSessionManagerFactory.Verify(mock => mock.GetInstanceAsync(), Times.Once);
        }

        [Fact]
        public async Task WindowsAudioSource_ActivateAsync_SecondActivationWithSameSessionManager_NoAction()
        {
            _output.WriteLine(TestSetupLogHeader);

            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();
            _output.WriteLine(TestSetupLogFooter);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            // Verify session manager event subscriptions
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);

            // Change the returned current session to ensure that any failure to raise events is not due to the sessions being the same
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns((IGlobalSystemMediaTransportControlsSessionWrapper)null);

            await ActivateAudioSourceAndVerifyEventsAsync(
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            // Verify session manager event subscriptions
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);
        }

        [Fact]
        public async Task WindowsAudioSource_ActivateAsync_SecondActivationWithDifferentSessionManager_AllEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockInitialSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockInitialSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockInitialSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var mockNewSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockNewSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };
            _output.WriteLine(TestSetupLogFooter);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            // Verify initial session manager event subscriptions
            mockInitialSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockInitialSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockInitialSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockInitialSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify initial session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);

            // Verify new session manager event subscriptions
            mockNewSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockNewSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);
            mockNewSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockNewSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify new session event subscriptions
            mockNewSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockNewSessionManager.Object);

            await ActivateAudioSourceAndVerifyEventsAsync(
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            // Verify initial session manager event subscriptions
            mockInitialSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockInitialSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockInitialSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockInitialSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);

            // Verify initial session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);

            // Verify new session manager event subscriptions
            mockNewSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockNewSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockNewSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockNewSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify new session event subscriptions
            mockNewSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockNewSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockNewSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockNewSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockNewSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);
        }
        #endregion ActivateAsync

        #region DeactivateAsync
        [Fact]
        public async Task WindowsAudioSource_DeactivateAsyncBeforeActivateAsync_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            await VerifyAllEventsAsync(async () => await _audioSource.DeactivateAsync(),
                playbackInfoChangedExpectation,
                trackProgressChangedExpectation,
                trackInfoChangedExpectation,
                settingsChangedExpectation);
        }

        [Fact]
        public async Task WindowsAudioSource_DeactivateAsyncAfterActivateAsync_AllEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = false
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = false
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = RepeatMode.Off
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = TimeSpan.Zero
            };
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = new TrackInfoChangedEventArgs()
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                }
            };
            _output.WriteLine(TestSetupLogFooter);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            // Verify session manager event subscriptions
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Never);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Never);

            // Verify session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Never);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Never);

            await VerifyAllEventsAsync(async () => await _audioSource.DeactivateAsync(),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            // Verify session manager event subscriptions
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                Times.Once);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                Times.Once);

            // Verify session event subscriptions
            mockInitialSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                Times.Once);
            mockInitialSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                Times.Once);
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

        #region Settings - Current Session Source
        [Fact]
        public void WindowsAudioSource_CurrentSessionSource_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionSource);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionSource_ValueUnchanged_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _audioSource.CurrentSessionSource = "TestSource";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionSource = _audioSource.CurrentSessionSource;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionSource_ValueChanged_EventRaised()
        {
            var newSource = "YetAnotherSource";
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSource
                }
            };

            _audioSource.CurrentSessionSource = "TestSource";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionSource = newSource;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }
        #endregion Settings - Current Session Source

        #region Settings - Current Session Type
        [Fact]
        public void WindowsAudioSource_CurrentSessionType_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionType);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionType_ValueUnchanged_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _audioSource.CurrentSessionType = "Music";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionType = _audioSource.CurrentSessionType;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionType_ValueChanged_EventRaised()
        {
            var newType = "MoreMusic";
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newType
                }
            };

            _audioSource.CurrentSessionType = "Music";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionType = newType;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }
        #endregion Settings - Current Session Type

        #region Settings - Current Session Capabilities
        [Fact]
        public void WindowsAudioSource_CurrentSessionCapabilities_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionCapabilities_ValueUnchanged_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _audioSource.CurrentSessionCapabilities = "SomewhatCapable";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionCapabilities = _audioSource.CurrentSessionCapabilities;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }

        [Fact]
        public void WindowsAudioSource_CurrentSessionCapabilities_ValueChanged_EventRaised()
        {
            var newCapabilities = "QuiteCapable";
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newCapabilities
                }
            };

            _audioSource.CurrentSessionCapabilities = "SomewhatCapable";
            VerifyAllEvents(() =>
            {
                _audioSource.CurrentSessionCapabilities = newCapabilities;
            },
            playbackInfoChangedExpectation,
            trackProgressChangedExpectation,
            trackInfoChangedExpectation,
            settingsChangedExpectation);
        }
        #endregion Settings - Current Session Capabilities

        #region Settings - Music Sessions Only
        [Fact]
        public void WindowsAudioSource_MusicSessionsOnly_HasCorrectDefaultValue()
        {
            Assert.False(_audioSource.MusicSessionsOnly);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_MusicSessionsOnly_ValueUnchanged_NoAction(bool initialMusicSessionsOnlyValue)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = initialMusicSessionsOnlyValue;

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetSessions()).Returns<IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper>>(null);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = _audioSource.MusicSessionsOnly,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_MusicSessionsOnly_Enabled_CheckForBetterSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Video;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Music;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object, mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = true,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_MusicSessionsOnly_Disabled_SetCurrentSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            // Set the 'new' session as the current session, since it'll be disallowed by the setting making the
            // 'initial' session still be the actual initial session upon activation
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object, mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Disallow the 'new' (non-music) session, since we've set that as the current session to start
            _audioSource.MusicSessionsOnly = true;

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = false,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }
        #endregion Settings - Music Sessions Only

        #region Settings - Session Source Disallow List
        [Fact]
        public void WindowsAudioSource_SessionSourceDisallowList_HasCorrectDefaultValue()
        {
            Assert.Empty(_audioSource.SessionSourceDisallowList);
        }

        [Fact]
        public async Task WindowsAudioSource_SessionSourceDisallowList_ValueUnchanged_NoAction()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.SessionSourceDisallowList = "UnwantedSession";

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetSessions()).Returns<IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper>>(null);

            _output.WriteLine(TestSetupLogFooter);
            
            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = _audioSource.SessionSourceDisallowList,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_SessionSourceDisallowList_FirstItemAdded_CheckForBetterSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object, mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = initialSessionSource,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_SessionSourceDisallowList_ValueChanged_CheckForBetterSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object, mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _audioSource.SessionSourceDisallowList = "UnwantedSession";

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = initialSessionSource,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_SessionSourceDisallowList_EmptyEntriesRemoved_OnlySettingUpdated(bool withInitialValue)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();

            var expectedDisallowList = "UnwantedSession";
            var newDisallowList = $",   ,,,   ,  {expectedDisallowList} ,  ,,,  ,";
            var newSettingsChanged = new SettingChangedEventExpectations
            {
                SessionSourceDisallowList = new SessionSourceDisallowListSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = expectedDisallowList
                }
            };

            if (withInitialValue)
            {
                _audioSource.SessionSourceDisallowList = newDisallowList;
            }

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = newDisallowList,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        public async Task WindowsAudioSource_SessionSourceDisallowList_LastItemRemoved_SetCurrentSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            // Set the 'new' session as the current session, since it'll be disallowed by the setting making the
            // 'initial' session still be the actual initial session upon activation
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockInitialSession.Object, mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Disallow the 'new' session, since we've set that as the current session to start
            _audioSource.SessionSourceDisallowList = newSessionSource;

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = string.Empty,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }
        #endregion Settings - Session Source Disallow List

        #region Session Manager State - Current Session Changed
        [Fact]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_ValidCurrentSession_AllEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NullSender_NoEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var playbackInfoExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoExpectation = new TrackInfoChangedEventExpectation();
            var settingsExpectation = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                playbackInfoExpectation,
                trackProgressExpectation,
                trackInfoExpectation,
                settingsExpectation);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, null, (CurrentSessionChangedEventArgs)null),
                playbackInfoExpectation,
                trackProgressExpectation,
                trackInfoExpectation,
                settingsExpectation);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NullCurrentSession_AllEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = false
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = false
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = RepeatMode.Off
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = TimeSpan.Zero
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = new TrackInfoChangedEventArgs()
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                }
            };

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_MusicSessionsOnly(bool musicSessionsOnly)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(!musicSessionsOnly),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once().When(!musicSessionsOnly),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!musicSessionsOnly),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            _audioSource.MusicSessionsOnly = musicSessionsOnly;

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_SessionSourceOnDisallowList(bool sessionSourceOnDisallowList)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!sessionSourceOnDisallowList),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            if (sessionSourceOnDisallowList)
            {
                _audioSource.SessionSourceDisallowList = newSessionSource;
            }

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NewSessionIsCurrentSession(bool newSessionIsCurrentSession)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Video;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = false;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(!newSessionIsCurrentSession),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once().When(!newSessionIsCurrentSession),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(!newSessionIsCurrentSession),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var expectedNewSession = newSessionIsCurrentSession ? mockInitialSession.Object : mockNewSession.Object;
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(expectedNewSession);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }
        #endregion Session Manager State - Current Session Changed

        #region Session Manager State - Sessions Changed
        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionAllowed_NoEventsRaised(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockInitialPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: true,
                isPauseEnabled: false,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: false,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: false,
                isRepeatEnabled: false);

            var initialPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialIsPlaying = initialPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool initialShuffle = true;
            RepeatMode initialRepeatMode = RepeatMode.RepeatContext;
            var initialPlaybackType = MediaPlaybackType.Music;
            var mockInitialPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockInitialPlaybackControls.Object,
                autoRepeatMode: initialRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: initialShuffle,
                playbackStatus: initialPlaybackStatus,
                playbackType: initialPlaybackType);

            var initialTrackInfo = CreateInitialTestTrackInfo();
            var initialPosition = TimeSpan.FromSeconds(5);
            var mockIntialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockIntialTimelineProperties.Object);
            mockInitialSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockInitialMediaProperties.Object).AsAsyncOperation());
            mockInitialSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(initialSessionSource);

            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockInitialSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = initialRepeatMode
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };

            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockInitialPlaybackControls.Object)
                }
            };

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Music;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = true;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = musicSessionsOnly;
            if (sessionSourceOnDisallowList)
            {
                _audioSource.SessionSourceDisallowList = "UnwantedSession";
            }

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionNullAndValidSessionAvailable(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var mockNewPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var newPlaybackType = MediaPlaybackType.Music;
            var newRepeatMode = RepeatMode.RepeatTrack;
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = true;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Args = newIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Args = newShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Args = newRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                Args = newPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                Args = newTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Value = newSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Value = newPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList),
                    Value = GetPlaybackCapabilitiesString(mockNewPlaybackControls.Object)
                }
            };

            _audioSource.MusicSessionsOnly = musicSessionsOnly;
            if (sessionSourceOnDisallowList)
            {
                _audioSource.SessionSourceDisallowList = "UnwantedSession";
            }

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionNullAndNoValidSessionAvailable(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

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
            var newPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newIsPlaying = newPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var newShuffle = true;
            var mockNewPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockNewPlaybackControls.Object,
                autoRepeatMode: newRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: newShuffle,
                playbackStatus: newPlaybackStatus,
                playbackType: newPlaybackType);

            var newTrackInfo = CreateNewTestTrackInfo();
            var newPosition = TimeSpan.FromSeconds(1);
            var mockNewTimelineProperties = CreateTimelinePropertiesMock(endTime: newTrackInfo.TrackLength, position: newPosition);
            var mockNewMediaProperties = CreateMediaPropertiesMock(
                trackTitle: newTrackInfo.TrackName,
                albumTitle: newTrackInfo.Album,
                trackArtist: newTrackInfo.Artist,
                playbackType: newPlaybackType,
                thumbnailImageStreamRef: null);

            var newSessionSource = "NewSession";
            var mockNewSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNewSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNewPlaybackInfo.Object);
            mockNewSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockNewTimelineProperties.Object);
            mockNewSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNewMediaProperties.Object).AsAsyncOperation());
            mockNewSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(newSessionSource);

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = musicSessionsOnly;
            if (sessionSourceOnDisallowList)
            {
                _audioSource.SessionSourceDisallowList = newSessionSource;
            }

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnSessionsChanged_MultipleSessionsAvailable_SelectsCorrectSession()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var commonSessionShuffle = true;
            var commonSessionRepeatMode = RepeatMode.RepeatTrack;
            var mockCommonPlaybackControls = CreatePlaybackControlsMock(
                isPlayEnabled: false,
                isPauseEnabled: true,
                isPlayPauseToggleEnabled: false,
                isNextEnabled: true,
                isPreviousEnabled: false,
                isPlaybackPositionEnabled: true,
                isShuffleEnabled: true,
                isRepeatEnabled: true);

            var commonSessionTrackInfo = CreateNewTestTrackInfo();
            var commonSessionPosition = TimeSpan.FromSeconds(1);
            var mockCommonTimelineProperties = CreateTimelinePropertiesMock(endTime: commonSessionTrackInfo.TrackLength, position: commonSessionPosition);

            var disallowedSessionPlaybackType = MediaPlaybackType.Music;
            var disallowedSessionPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var disallowedSessionIsPlaying = disallowedSessionPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var mockDisallowedPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockCommonPlaybackControls.Object,
                autoRepeatMode: commonSessionRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: commonSessionShuffle,
                playbackStatus: disallowedSessionPlaybackStatus,
                playbackType: disallowedSessionPlaybackType);

            var mockDisallowedMediaProperties = CreateMediaPropertiesMock(
                trackTitle: commonSessionTrackInfo.TrackName,
                albumTitle: commonSessionTrackInfo.Album,
                trackArtist: commonSessionTrackInfo.Artist,
                playbackType: disallowedSessionPlaybackType,
                thumbnailImageStreamRef: null);

            var disallowedSessionSource = "DisallowedSession";
            var mockDisallowedSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockDisallowedSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockDisallowedPlaybackInfo.Object);
            mockDisallowedSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockCommonTimelineProperties.Object);
            mockDisallowedSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockDisallowedMediaProperties.Object).AsAsyncOperation());
            mockDisallowedSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(disallowedSessionSource);


            var nonMusicSessionPlaybackType = MediaPlaybackType.Video;
            var nonMusicSessionPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var nonMusicSessionIsPlaying = nonMusicSessionPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var mockNonMusicPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockCommonPlaybackControls.Object,
                autoRepeatMode: commonSessionRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: commonSessionShuffle,
                playbackStatus: nonMusicSessionPlaybackStatus,
                playbackType: nonMusicSessionPlaybackType);

            var mockNonMusicMediaProperties = CreateMediaPropertiesMock(
                trackTitle: commonSessionTrackInfo.TrackName,
                albumTitle: commonSessionTrackInfo.Album,
                trackArtist: commonSessionTrackInfo.Artist,
                playbackType: nonMusicSessionPlaybackType,
                thumbnailImageStreamRef: null);

            var nonMusicSessionSource = "VideoSession";
            var mockNonMusicSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockNonMusicSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockNonMusicPlaybackInfo.Object);
            mockNonMusicSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockCommonTimelineProperties.Object);
            mockNonMusicSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockNonMusicMediaProperties.Object).AsAsyncOperation());
            mockNonMusicSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(nonMusicSessionSource);

            var validSessionPlaybackType = MediaPlaybackType.Music;
            var validSessionPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
            var validSessionIsPlaying = validSessionPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var mockValidPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockCommonPlaybackControls.Object,
                autoRepeatMode: commonSessionRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: commonSessionShuffle,
                playbackStatus: validSessionPlaybackStatus,
                playbackType: validSessionPlaybackType);

            var mockValidMediaProperties = CreateMediaPropertiesMock(
                trackTitle: commonSessionTrackInfo.TrackName,
                albumTitle: commonSessionTrackInfo.Album,
                trackArtist: commonSessionTrackInfo.Artist,
                playbackType: validSessionPlaybackType,
                thumbnailImageStreamRef: null);

            var validSessionSource = "ValidStoppedSession";
            var mockValidSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockValidSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockValidPlaybackInfo.Object);
            mockValidSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockCommonTimelineProperties.Object);
            mockValidSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockValidMediaProperties.Object).AsAsyncOperation());
            mockValidSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(validSessionSource);

            var expectedPlaybackType = MediaPlaybackType.Music;
            var expectedPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var expectedIsPlaying = expectedPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var mockExpectedPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockCommonPlaybackControls.Object,
                autoRepeatMode: commonSessionRepeatMode.ToMediaPlaybackAutoRepeatMode(),
                isShuffleActive: commonSessionShuffle,
                playbackStatus: expectedPlaybackStatus,
                playbackType: expectedPlaybackType);

            var mockExpectedMediaProperties = CreateMediaPropertiesMock(
                trackTitle: commonSessionTrackInfo.TrackName,
                albumTitle: commonSessionTrackInfo.Album,
                trackArtist: commonSessionTrackInfo.Artist,
                playbackType: expectedPlaybackType,
                thumbnailImageStreamRef: null);

            var expectedSessionSource = "ValidPlayingSession";
            var mockExpectedSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockExpectedSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockExpectedPlaybackInfo.Object);
            mockExpectedSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockCommonTimelineProperties.Object);
            mockExpectedSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult(mockExpectedMediaProperties.Object).AsAsyncOperation());
            mockExpectedSession.SetupGet(mock => mock.SourceAppUserModelId).Returns(expectedSessionSource);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = commonSessionShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = commonSessionRepeatMode
                }
            };

            var newTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = commonSessionPosition
            };

            var newTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = commonSessionTrackInfo
            };

            var newSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionSource = new CurrentSessionSourceSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = expectedSessionSource
                },
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = expectedPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockCommonPlaybackControls.Object)
                }
            };

            _audioSource.MusicSessionsOnly = true;
            _audioSource.SessionSourceDisallowList = disallowedSessionSource;

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper>
            {
                mockDisallowedSession.Object,
                mockNonMusicSession.Object,
                mockValidSession.Object,
                mockExpectedSession.Object
            };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnSessionsChanged_EmptySessionsList_NoEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = true;
            _audioSource.SessionSourceDisallowList = "UnwantedSession";

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnSessionsChanged_NullSessionsList_NoEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = true;
            _audioSource.SessionSourceDisallowList = "UnwantedSession";

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSessionManager.Setup(mock => mock.GetSessions()).Returns<IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper>>(null);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }

        [Fact]
        public async Task WindowsAudioSource_OnSessionsChanged_NullSender_NoEventsRaised()
        {
            _output.WriteLine(TestSetupLogHeader);

            // Arrange
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var newPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var newTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var newTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var newSettingsChanged = new SettingChangedEventExpectations();

            _audioSource.MusicSessionsOnly = true;
            _audioSource.SessionSourceDisallowList = "UnwantedSession";

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            _output.WriteLine(TestSetupLogFooter);
            _output.WriteLine(TestCodeLogHeader);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, (IGlobalSystemMediaTransportControlsSessionManagerWrapper)null, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            _output.WriteLine(TestCodeLogFooter);
        }
        #endregion Session Manager State - Sessions Changed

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

            var expectedSettingsChanged = new SettingChangedEventExpectations();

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

            var expectedSettingsChanged = new SettingChangedEventExpectations();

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

            var expectedSettingsChanged = new SettingChangedEventExpectations();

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

            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation(
                    Times.Once().When(initialPlaybackType != expectedPlaybackType),
                    expectedPlaybackType.ToString())
            };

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
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation(
                    Times.Once().When(initialSessionCapabilitiesSetting != expectedSessionCapabilitiesSetting),
                    GetPlaybackCapabilitiesString(mockPlaybackControls.Object))
            };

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
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation(
                    Times.Once(),
                    expectedPlaybackType.ToString()),
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation(
                    Times.Once(),
                    GetPlaybackCapabilitiesString(mockPlaybackControls.Object))
            };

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
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation(
                    Times.Once(),
                    expectedPlaybackType),
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation(
                    Times.Once(),
                    GetPlaybackCapabilitiesString(mockPlaybackControls.Object))
            };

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
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation(
                    Times.Once(),
                    GetPlaybackCapabilitiesString(mockPlaybackControls.Object))
            };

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
            var expectedSettingsChanged = new SettingChangedEventExpectations();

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
            var expectedSettingsChanged = new SettingChangedEventExpectations();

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

            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation(
                    Times.Once().When(initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled),
                    GetPlaybackCapabilitiesString(mockPlaybackControls.Object))
            };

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

        private async Task ActivateAudioSourceAndVerifyEventsAsync(
            PlaybackInfoChangedEventExpectations playbackInfoExpectation,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectation)
        {
            await VerifyAllEventsAsync(
                async () => await _audioSource.ActivateAsync(),
                playbackInfoExpectation,
                trackProgressExpectation,
                trackInfoExpectation,
                settingChangedExpectation,
                testCodeLogHeaderOverride: TestAudioSourceActivationLogHeader,
                testCodeLogFooterOverride: TestAudioSourceActivationLogFooter);
        }

        private async Task VerifyAllEventsAsync(
            Func<Task> testCode,
            PlaybackInfoChangedEventExpectations playbackInfoExpectation,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectation,
            string testCodeLogHeaderOverride = null,
            string testCodeLogFooterOverride = null)
        {
            using (var isPlayingChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateIsPlayingChangedVerifier(_audioSource))
            using (var shuffleChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateShuffleChangedVerifier(_audioSource))
            using (var repeatModeChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateRepeatModeChangedVerifier(_audioSource))
            using (var trackProgressChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackProgressChangedVerifier(_audioSource))
            using (var trackInfoChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateTrackInfoChangedVerifier(_audioSource))
            using (var settingChangedEventVerifier = AudioSourceEventInvocationVerifierFactory.CreateSettingChangedVerifier(_audioSource))
            {
                _output.WriteLine(testCodeLogHeaderOverride ?? TestCodeLogHeader);
                await testCode();
                _output.WriteLine(testCodeLogFooterOverride ?? TestCodeLogFooter);

                isPlayingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectation.IsPlaying.Args,
                    playbackInfoExpectation.IsPlaying.Invocations);

                shuffleChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectation.Shuffle.Args,
                    playbackInfoExpectation.Shuffle.Invocations);


                repeatModeChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectation.RepeatMode.Args,
                    playbackInfoExpectation.RepeatMode.Invocations);

                trackProgressChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: trackProgressExpectation.Args,
                    trackProgressExpectation.Invocations);

                trackInfoChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: trackInfoExpectation.Args,
                    trackInfoExpectation.Invocations,
                    new LambdaEqualityComparer<TrackInfoChangedEventArgs>(IsTrackInfoEqual));

                settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: settingChangedExpectation.CurrentSessionSource.Args,
                        settingChangedExpectation.CurrentSessionSource.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectation.CurrentSessionSource.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectation.CurrentSessionSource.Value, _audioSource.CurrentSessionSource);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectation.SessionSourceDisallowList.Args,
                    settingChangedExpectation.SessionSourceDisallowList.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectation.SessionSourceDisallowList.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectation.SessionSourceDisallowList.Value, _audioSource.SessionSourceDisallowList);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectation.CurrentSessionType.Args,
                    settingChangedExpectation.CurrentSessionType.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectation.CurrentSessionType.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectation.CurrentSessionType.Value, _audioSource.CurrentSessionType);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectation.MusicSessionsOnly.Args,
                    settingChangedExpectation.MusicSessionsOnly.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectation.MusicSessionsOnly.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectation.MusicSessionsOnly.Value, _audioSource.MusicSessionsOnly);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectation.CurrentSessionCapabilities.Args,
                    settingChangedExpectation.CurrentSessionCapabilities.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectation.CurrentSessionCapabilities.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectation.CurrentSessionCapabilities.Value, _audioSource.CurrentSessionCapabilities);
                }

                // Expect no other settings changed events to be raised
                settingChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualSettingChangedArgs) =>
                        _audioSource == actualSender &&
                        settingChangedExpectation.CurrentSessionSource.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectation.SessionSourceDisallowList.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectation.CurrentSessionType.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectation.MusicSessionsOnly.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectation.CurrentSessionCapabilities.Args.SettingName != actualSettingChangedArgs.SettingName,
                    Times.Never,
                    userContext: "Unexpected settings changed");
            }
        }

        private void VerifyAllEvents(
            Action testCode,
            PlaybackInfoChangedEventExpectations playbackInfoExpectation,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectation,
            string testCodeLogHeaderOverride = null,
            string testCodeLogFooterOverride = null)
        {
            VerifyAllEventsAsync(() =>
            {
                testCode();
                return Task.CompletedTask;
            },
            playbackInfoExpectation,
            trackProgressExpectation,
            trackInfoExpectation,
            settingChangedExpectation,
            testCodeLogHeaderOverride,
            testCodeLogFooterOverride)
                .GetAwaiter()
                .GetResult();
        }

        private void VerifyPlaybackInfoEvents(
            Action testCode,
            bool isPlayingChangedShouldRaise,
            bool shuffleChangedShouldRaise,
            bool repeatModeChangedShouldRaise,
            bool expectedIsPlaying,
            bool expectedShuffle,
            RepeatMode expectedRepeatMode,
            SettingChangedEventExpectations expectedSettingChangedEvents)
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
                        expectedArgs: expectedSettingChangedEvents.CurrentSessionSource.Args,
                        expectedSettingChangedEvents.CurrentSessionSource.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: expectedSettingChangedEvents.SessionSourceDisallowList.Args,
                        expectedSettingChangedEvents.SessionSourceDisallowList.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: expectedSettingChangedEvents.CurrentSessionType.Args,
                        expectedSettingChangedEvents.CurrentSessionType.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: expectedSettingChangedEvents.MusicSessionsOnly.Args,
                        expectedSettingChangedEvents.MusicSessionsOnly.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: expectedSettingChangedEvents.CurrentSessionCapabilities.Args,
                        expectedSettingChangedEvents.CurrentSessionCapabilities.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                    // Expect no other settings changed events to be raised
                    settingChangedEventVerifier.WaitAndVerify(
                        (actualSender, actualSettingChangedArgs) =>
                            _audioSource == actualSender &&
                            expectedSettingChangedEvents.CurrentSessionSource.Args.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.SessionSourceDisallowList.Args.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.CurrentSessionType.Args.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.MusicSessionsOnly.Args.SettingName != actualSettingChangedArgs.SettingName &&
                            expectedSettingChangedEvents.CurrentSessionCapabilities.Args.SettingName != actualSettingChangedArgs.SettingName,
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

        public static string GetPlaybackCapabilitiesString(IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper playbackControls)
        {
            if (playbackControls == null)
            {
                return string.Empty;
            }
            else
            {
                var isPlayPauseCapable = playbackControls.IsPlayEnabled || playbackControls.IsPauseEnabled || playbackControls.IsPlayPauseToggleEnabled;
                var isNextPreviousCapable = playbackControls.IsNextEnabled || playbackControls.IsPreviousEnabled;
                return $"Play/Pause={isPlayPauseCapable}; Next/Previous={isNextPreviousCapable}; Progress={playbackControls.IsPlaybackPositionEnabled}; Shuffle={playbackControls.IsShuffleEnabled}; Repeat={playbackControls.IsRepeatEnabled}";
            }
        }
        #endregion Helpers
    }
}
