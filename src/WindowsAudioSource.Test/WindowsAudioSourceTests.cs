using AudioBand.AudioSource;
using Moq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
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
        // Constants for logs to make test output easier to follow
        private const string TestAudioSourceActivationLogHeader = "-----START AUDIO SOURCE ACTIVATION-----";
        private const string TestAudioSourceActivationLogFooter = "-----END AUDIO SOURCE ACTIVATION-----";
        private const string TestCodeLogHeader = "-----START TEST CODE-----";
        private const string TestCodeLogFooter = "-----END TEST CODE-----";

        // Paths to test images to use as album art
        private static readonly string TestArtPath1 = Path.GetFullPath("Assets/test_art_1.png");
        private static readonly string TestArtPath2 = Path.GetFullPath("Assets/test_art_2.png");

        private readonly ITestOutputHelper _output;
        private readonly Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory> _mockSessionManagerFactory;
        private readonly Mock<IApiInformationProvider> _mockApiInformationProvider;
        private readonly Mock<IAssemblyCustomAttributeProvider> _mockAssemblyCustomAttributeProvider;
        private readonly WindowsAudioSource _audioSource;

        public WindowsAudioSourceTests(ITestOutputHelper output)
        {
            _output = output;
            _mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();

            _mockApiInformationProvider = new Mock<IApiInformationProvider>();
            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(true);

            _mockAssemblyCustomAttributeProvider = new Mock<IAssemblyCustomAttributeProvider>();
            _mockAssemblyCustomAttributeProvider.Setup(mock => mock.GetCustomAttribute<AssemblyInformationalVersionAttribute>(It.IsAny<Assembly>()))
                .Returns(new AssemblyInformationalVersionAttribute("Test"));

            _audioSource = new WindowsAudioSource(_mockSessionManagerFactory.Object, _mockApiInformationProvider.Object, _mockAssemblyCustomAttributeProvider.Object)
            {
                Logger = new AudioSourceTestLogger(output)
            };
        }
        #endregion Setup

        #region Creation
        [Fact]
        [Trait("Creation", "Construct")]
        public void WindowsAudioSource_Create()
        {
            Assert.NotNull(new WindowsAudioSource());
        }

        [Fact]
        [Trait("Creation", "Construct")]
        public void WindowsAudioSource_CreateWithDependencies()
        {
            // Use separate mocks here with no setup, since we expect the constructor not to call any methods on them
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();
            var mockAssemblyCustomAttributeProvider =new Mock<IAssemblyCustomAttributeProvider>();

            Assert.NotNull(new WindowsAudioSource(mockSessionManagerFactory.Object, mockApiInformationProvider.Object, mockAssemblyCustomAttributeProvider.Object));
        }

        [Fact]
        [Trait("Creation", "Construct")]
        public void WindowsAudioSource_CreateWithNullSessionManagerFactory_ThrowsArgumentNullException()
        {
            // Use separate mocks here with no setup, since we expect the constructor not to call any methods on them
            var expectedExceptionParamName = "windowsAudioSessionManagerFactory";
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();
            var mockAssemblyCustomAttributeProvider = new Mock<IAssemblyCustomAttributeProvider>();

            Assert.Throws<ArgumentNullException>(expectedExceptionParamName, () => new WindowsAudioSource(null, mockApiInformationProvider.Object, mockAssemblyCustomAttributeProvider.Object));
        }

        [Fact]
        [Trait("Creation", "Construct")]
        public void WindowsAudioSource_CreateWithNullApiInformationProvider_ThrowsArgumentNullException()
        {
            // Use separate mocks here with no setup, since we expect the constructor not to call any methods on them
            var expectedExceptionParamName = "apiInformationProvider";
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockAssemblyCustomAttributeProvider = new Mock<IAssemblyCustomAttributeProvider>();

            Assert.Throws<ArgumentNullException>(expectedExceptionParamName, () => new WindowsAudioSource(mockSessionManagerFactory.Object, null, mockAssemblyCustomAttributeProvider.Object));
        }

        [Fact]
        [Trait("Creation", "Construct")]
        public void WindowsAudioSource_CreateWithNullAssemblyCustomAttributeProvider_ThrowsArgumentNullException()
        {
            // Use separate mocks here with no setup, since we expect the constructor not to call any methods on them
            var expectedExceptionParamName = "assemblyCustomAttributeProvider";
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();

            Assert.Throws<ArgumentNullException>(expectedExceptionParamName, () => new WindowsAudioSource(mockSessionManagerFactory.Object, mockApiInformationProvider.Object, null));
        }
        #endregion Creation

        #region Cleanup
        [Fact(Timeout = 5000)]
        [Trait("Cleanup", "GarbageCollection")]
        public async Task WindowsAudioSource_DiscardReference_ObjectGarbageCollected()
        {
            var audioSource = new WindowsAudioSource()
            {
                Logger = new AudioSourceTestLogger(_output)
            };
            Assert.NotNull(audioSource);

            // Take a weak ref so we can check that the object gets collected
            var weakAudioSource = new WeakReference<IAudioSource>(audioSource);

            await audioSource.ActivateAsync();
            await audioSource.DeactivateAsync();

            // Disable this warning since we are intentionally setting the variable to null so that it is eligible for garbage collection
#pragma warning disable IDE0059 // Unnecessary assignment of a value
            audioSource = null;
#pragma warning restore IDE0059 // Unnecessary assignment of a value

            // Force garbage collection, wait on finalizers, and force a second collection for any objects
            // the first collection added to the finalization queue
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.False(weakAudioSource.TryGetTarget(out var strongAudioSource), "Weak reference should fail to retrieve the target object.");
            Assert.Null(strongAudioSource);
        }
        #endregion Cleanup

        #region Name Property
        [Theory]
        [Trait("Properties", "Name")]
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

        #region Logger Property
        [Fact]
        [Trait("Properties", "Logger")]
        public void WindowsAudioSource_GetLogger_WithNoLoggerSet_ReturnsNull()
        {
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();
            var mockAssemblyCustomAttributeProvider = new Mock<IAssemblyCustomAttributeProvider>();
            var audioSource = new WindowsAudioSource(mockSessionManagerFactory.Object, mockApiInformationProvider.Object, mockAssemblyCustomAttributeProvider.Object);

            Assert.Null(audioSource.Logger);
        }

        [Fact]
        [Trait("Properties", "Logger")]
        public void WindowsAudioSource_GetLogger_WithLoggerSet_ReturnsLogger()
        {
            var mockSessionManagerFactory = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapperFactory>();
            var mockApiInformationProvider = new Mock<IApiInformationProvider>();
            var mockAssemblyCustomAttributeProvider = new Mock<IAssemblyCustomAttributeProvider>();
            var mockLogger = new Mock<IAudioSourceLogger>();
            var audioSource = new WindowsAudioSource(mockSessionManagerFactory.Object, mockApiInformationProvider.Object, mockAssemblyCustomAttributeProvider.Object)
            {
                Logger = mockLogger.Object
            };

            Assert.Equal(mockLogger.Object, audioSource.Logger);
        }
        #endregion Logger Property

        #region Version Property
        [Fact]
        [Trait("Properties", "Version")]
        public void WindowsAudioSource_GetVersion_WithValidVersion_ReturnsVersion()
        {
            var expectedVersion = "0.1.2.3";
            var testInformationalVersionAttribute = new AssemblyInformationalVersionAttribute(expectedVersion);
            _mockAssemblyCustomAttributeProvider.Setup(mock => mock.GetCustomAttribute<AssemblyInformationalVersionAttribute>(It.IsAny<Assembly>()))
                .Returns(testInformationalVersionAttribute);

            var actualVersion = _audioSource.Version;
            Assert.Equal(expectedVersion, actualVersion);

        }

        [Fact]
        [Trait("Properties", "Version")]
        public void WindowsAudioSource_GetVersion_WithVersionTag_ReturnsDevelopmentVersion()
        {
#if DEBUG
            var expectedBuildConfig = "Debug";
#else
            var expectedBuildConfig = "Release";
#endif
            var expectedBuildType = "Development";

            var versionTag = "$version$";
            var testInformationalVersionAttribute = new AssemblyInformationalVersionAttribute(versionTag);
            _mockAssemblyCustomAttributeProvider.Setup(mock => mock.GetCustomAttribute<AssemblyInformationalVersionAttribute>(It.IsAny<Assembly>()))
                .Returns(testInformationalVersionAttribute);

            var actualVersion = _audioSource.Version;
            var actualVersionComponents = actualVersion.Split('_');
            Assert.Equal(3, actualVersionComponents.Length);

            var actualBuildType = actualVersionComponents[0];
            var actualBuildConfig = actualVersionComponents[1];
            var actualBuildDateTime = actualVersionComponents[2];
            Assert.Equal(expectedBuildType, actualBuildType);
            Assert.Equal(expectedBuildConfig, actualBuildConfig);
            Assert.True(DateTime.TryParse(actualBuildDateTime, out _));
        }
        #endregion Version Property

        #region ActivateAsync
        [Fact]
        [Trait("Activation", "Activate")]
        public async Task WindowsAudioSource_ActivateAsync_WithValidApiVersionAndSessionManager_AllEventsRaised()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Activation", "Activate")]
        public async Task WindowsAudioSource_ActivateAsync_WithUnsupportedApiContract_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _mockApiInformationProvider.Setup(mock => mock.IsApiContractPresent(It.IsAny<string>(), It.IsAny<ushort>()))
                .Returns(false);

            await ActivateAudioSourceAndVerifyEventsAsync(
                playbackInfoChangedExpectation,
                trackProgressChangedExpectation,
                trackInfoChangedExpectation,
                settingsChangedExpectation);

            _mockSessionManagerFactory.Verify(mock => mock.GetInstanceAsync(), Times.Never);
        }

        [Fact]
        [Trait("Activation", "Activate")]
        public async Task WindowsAudioSource_ActivateAsync_WithNullSessionManager_NoAction()
        {
            var playbackInfoChangedExpectation = new PlaybackInfoChangedEventExpectations();
            var trackProgressChangedExpectation = new TrackProgressChangedEventExpectation();
            var trackInfoChangedExpectation = new TrackInfoChangedEventExpectation();
            var settingsChangedExpectation = new SettingChangedEventExpectations();

            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync())
                .ReturnsAsync((IGlobalSystemMediaTransportControlsSessionManagerWrapper)null);

            await ActivateAudioSourceAndVerifyEventsAsync(
                playbackInfoChangedExpectation,
                trackProgressChangedExpectation,
                trackInfoChangedExpectation,
                settingsChangedExpectation);

            _mockSessionManagerFactory.Verify(mock => mock.GetInstanceAsync(), Times.Once);
        }

        [Fact]
        [Trait("Activation", "Activate")]
        public async Task WindowsAudioSource_ActivateAsync_SecondActivationWithSameSessionManager_NoAction()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            // Change the returned current session to ensure that any failure to raise events is not due to the sessions being the same
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns((IGlobalSystemMediaTransportControlsSessionWrapper)null);

            // Second activation
            await ActivateAudioSourceAndVerifyEventsAsync(
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Activation", "Activate")]
        public async Task WindowsAudioSource_ActivateAsync_SecondActivationWithDifferentSessionManager_AllEventsRaised()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            // Verify initial session manager and session event subscriptions
            VerifySessionManagerEventSubscriptions(mockInitialSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            // Verify new session manager and session event subscriptions
            VerifySessionManagerEventSubscriptions(mockNewSessionManager, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Switch to a different session manager instance
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockNewSessionManager.Object);

            // Second activation
            await ActivateAudioSourceAndVerifyEventsAsync(
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            // Verify initial session manager and session event subscriptions
            VerifySessionManagerEventSubscriptions(mockInitialSessionManager, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);

            // Verify new session manager and session event subscriptions
            VerifySessionManagerEventSubscriptions(mockNewSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }
        #endregion ActivateAsync

        #region DeactivateAsync
        [Fact]
        [Trait("Activation", "Deactivate")]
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
        [Trait("Activation", "Deactivate")]
        public async Task WindowsAudioSource_DeactivateAsyncAfterActivateAsync_AllEventsRaised()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            await VerifyAllEventsAsync(async () => await _audioSource.DeactivateAsync(),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
        }
        #endregion DeactivateAsync

        #region Controls
        [Theory]
        [Trait("Controls", "Play")]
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
        [Trait("Controls", "Pause")]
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
        [Trait("Controls", "Next")]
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
        [Trait("Controls", "Previous")]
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
        [Trait("Controls", "Progress")]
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
        [Trait("Controls", "Progress")]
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
        [Trait("Controls", "Repeat")]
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
        [Trait("Controls", "Shuffle")]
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
        [Trait("Controls", "Volume")]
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
        [Trait("Settings", "CurrentSessionSource")]
        public void WindowsAudioSource_CurrentSessionSource_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionSource);
        }

        [Fact]
        [Trait("Settings", "CurrentSessionSource")]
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
        [Trait("Settings", "CurrentSessionSource")]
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
        [Trait("Settings", "CurrentSessionType")]
        public void WindowsAudioSource_CurrentSessionType_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionType);
        }

        [Fact]
        [Trait("Settings", "CurrentSessionType")]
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
        [Trait("Settings", "CurrentSessionType")]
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
        [Trait("Settings", "CurrentSessionCapabilities")]
        public void WindowsAudioSource_CurrentSessionCapabilities_HasCorrectDefaultValue()
        {
            Assert.Equal(string.Empty, _audioSource.CurrentSessionCapabilities);
        }

        [Fact]
        [Trait("Settings", "CurrentSessionCapabilities")]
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
        [Trait("Settings", "CurrentSessionCapabilities")]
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
        [Trait("Settings", "MusicSessionsOnly")]
        public void WindowsAudioSource_MusicSessionsOnly_HasCorrectDefaultValue()
        {
            Assert.False(_audioSource.MusicSessionsOnly);
        }

        [Theory]
        [Trait("Settings", "MusicSessionsOnly")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_MusicSessionsOnly_ValueUnchanged_NoAction(bool initialMusicSessionsOnlyValue)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            mockSessionManager.Setup(mock => mock.GetSessions()).Returns<IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper>>(null);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = _audioSource.MusicSessionsOnly,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Settings", "MusicSessionsOnly")]
        public async Task WindowsAudioSource_MusicSessionsOnly_Enabled_CheckForBetterSession()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = true,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Settings", "MusicSessionsOnly")]
        public async Task WindowsAudioSource_MusicSessionsOnly_Disabled_SetCurrentSession()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.MusicSessionsOnly = false,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }
        #endregion Settings - Music Sessions Only

        #region Settings - Session Source Disallow List
        [Fact]
        [Trait("Settings", "SessionSourceDisallowList")]
        public void WindowsAudioSource_SessionSourceDisallowList_HasCorrectDefaultValue()
        {
            Assert.Empty(_audioSource.SessionSourceDisallowList);
        }

        [Fact]
        [Trait("Settings", "SessionSourceDisallowList")]
        public async Task WindowsAudioSource_SessionSourceDisallowList_ValueUnchanged_NoAction()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            mockSessionManager.Setup(mock => mock.GetSessions()).Returns<IReadOnlyList<IGlobalSystemMediaTransportControlsSessionWrapper>>(null);
            
            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = _audioSource.SessionSourceDisallowList,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Settings", "SessionSourceDisallowList")]
        public async Task WindowsAudioSource_SessionSourceDisallowList_FirstItemAdded_CheckForBetterSession()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = initialSessionSource,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Settings", "SessionSourceDisallowList")]
        public async Task WindowsAudioSource_SessionSourceDisallowList_ValueChanged_CheckForBetterSession()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = initialSessionSource,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }

        [Theory]
        [Trait("Settings", "SessionSourceDisallowList")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_SessionSourceDisallowList_EmptyEntriesRemoved_OnlySettingUpdated(bool withInitialValue)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = newDisallowList,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("Settings", "SessionSourceDisallowList")]
        public async Task WindowsAudioSource_SessionSourceDisallowList_LastItemRemoved_SetCurrentSession()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            // Act+Assert
            VerifyAllEvents(
                () => _audioSource.SessionSourceDisallowList = string.Empty,
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }
        #endregion Settings - Session Source Disallow List

        #region Session Manager State - Current Session Changed
        [Fact]
        [Trait("SessionManager", "CurrentSessionChanged")]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_ValidCurrentSession_AllEventsRaised()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("SessionManager", "CurrentSessionChanged")]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NullSender_NoEventsRaised()
        {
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

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, null, (CurrentSessionChangedEventArgs)null),
                playbackInfoExpectation,
                trackProgressExpectation,
                trackInfoExpectation,
                settingsExpectation);
        }

        [Fact]
        [Trait("SessionManager", "CurrentSessionChanged")]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NullCurrentSession_AllEventsRaised()
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns<IGlobalSystemMediaTransportControlsSessionWrapper>(null);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once);
        }

        [Theory]
        [Trait("SessionManager", "CurrentSessionChanged")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_MusicSessionsOnly(bool musicSessionsOnly)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once().When(!musicSessionsOnly));
            VerifySessionEventSubscriptions(mockNewSession, Times.Once().When(!musicSessionsOnly), Times.Never);
        }

        [Theory]
        [Trait("SessionManager", "CurrentSessionChanged")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_SessionSourceOnDisallowList(bool sessionSourceOnDisallowList)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockNewSession.Object);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once().When(!sessionSourceOnDisallowList));
            VerifySessionEventSubscriptions(mockNewSession, Times.Once().When(!sessionSourceOnDisallowList), Times.Never);
        }

        [Theory]
        [Trait("SessionManager", "CurrentSessionChanged")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task WindowsAudioSource_OnCurrentSessionChanged_NewSessionIsCurrentSession(bool newSessionIsCurrentSession)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            var expectedNewSession = newSessionIsCurrentSession ? mockInitialSession.Object : mockNewSession.Object;
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(expectedNewSession);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.CurrentSessionChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Once().When(!newSessionIsCurrentSession));
            VerifySessionEventSubscriptions(mockNewSession, Times.Once().When(!newSessionIsCurrentSession), Times.Never);
        }
        #endregion Session Manager State - Current Session Changed

        #region Session Manager State - Sessions Changed
        [Theory]
        [Trait("SessionManager", "SessionsChanged")]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionAllowed_NoEventsRaised(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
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
            var mockInitialTimelineProperties = CreateTimelinePropertiesMock(endTime: initialTrackInfo.TrackLength, position: initialPosition);
            var mockInitialMediaProperties = CreateMediaPropertiesMock(
                trackTitle: initialTrackInfo.TrackName,
                albumTitle: initialTrackInfo.Album,
                trackArtist: initialTrackInfo.Artist,
                playbackType: initialPlaybackType,
                thumbnailImageStreamRef: null);

            var initialSessionSource = "InitialSession";
            var mockInitialSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockInitialSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockInitialPlaybackInfo.Object);
            mockInitialSession.Setup(mock => mock.GetTimelineProperties()).Returns(mockInitialTimelineProperties.Object);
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockInitialSession, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);
        }

        [Theory]
        [Trait("SessionManager", "SessionsChanged")]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionNullAndValidSessionAvailable(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Once().When(musicSessionsOnly || sessionSourceOnDisallowList), Times.Never);
        }

        [Theory]
        [Trait("SessionManager", "SessionsChanged")]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task WindowsAudioSource_OnSessionsChanged_CurrentSessionNullAndNoValidSessionAvailable(bool musicSessionsOnly, bool sessionSourceOnDisallowList)
        {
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper> { mockNewSession.Object };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockNewSession, Times.Never, Times.Never);
        }

        [Fact]
        [Trait("SessionManager", "SessionsChanged")]
        public async Task WindowsAudioSource_OnSessionsChanged_MultipleSessionsAvailable_SelectsCorrectSession()
        {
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

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockDisallowedSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockNonMusicSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockValidSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockExpectedSession, Times.Never, Times.Never);

            var sessions = new List<IGlobalSystemMediaTransportControlsSessionWrapper>
            {
                mockDisallowedSession.Object,
                mockNonMusicSession.Object,
                mockValidSession.Object,
                mockExpectedSession.Object
            };
            mockSessionManager.Setup(mock => mock.GetSessions()).Returns(sessions);

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);

            VerifySessionManagerEventSubscriptions(mockSessionManager, Times.Once, Times.Never);
            VerifySessionEventSubscriptions(mockDisallowedSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockNonMusicSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockValidSession, Times.Never, Times.Never);
            VerifySessionEventSubscriptions(mockExpectedSession, Times.Once, Times.Never);
        }

        [Fact]
        [Trait("SessionManager", "SessionsChanged")]
        public async Task WindowsAudioSource_OnSessionsChanged_EmptySessionsList_NoEventsRaised()
        {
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

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        [Trait("SessionManager", "SessionsChanged")]
        public async Task WindowsAudioSource_OnSessionsChanged_NullSessionsList_NoEventsRaised()
        {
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

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, mockSessionManager.Object, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }

        [Fact]
        [Trait("SessionManager", "SessionsChanged")]
        public async Task WindowsAudioSource_OnSessionsChanged_NullSender_NoEventsRaised()
        {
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

            // Act+Assert
            VerifyAllEvents(
                () => mockSessionManager.Raise(mock => mock.SessionsChanged += null, (IGlobalSystemMediaTransportControlsSessionManagerWrapper)null, (CurrentSessionChangedEventArgs)null),
                newPlaybackInfoChanged,
                newTrackProgressChanged,
                newTrackInfoChanged,
                newSettingsChanged);
        }
        #endregion Session Manager State - Sessions Changed

        #region Session State - Playback Info Changed
        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var playbackType = MediaPlaybackType.Music;
            var mockPlaybackInfo = CreatePlaybackInfoMock(
                controls: mockPlaybackControls.Object,
                autoRepeatMode: MediaPlaybackAutoRepeatMode.None,
                isShuffleActive: false,
                playbackStatus: initialPlaybackStatus,
                playbackType: playbackType
                );

            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns(mockPlaybackInfo.Object);
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(initialIsPlaying),
                    Args = initialIsPlaying
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once().When(expectedIsPlaying != initialIsPlaying),
                    Args = expectedIsPlaying
                }
            };

            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(expectedPlaybackStatus);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When(initialShuffle ?? false),
                    Args = initialShuffle ?? false
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once().When((expectedShuffle ?? false) != (initialShuffle ?? false)),
                    Args = expectedShuffle ?? false
                }
            };

            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(expectedShuffle);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(initialRepeatMode.ToRepeatMode() != RepeatMode.Off),
                    Args = initialRepeatMode.ToRepeatMode()
                }
            };

            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once().When(expectedRepeatMode.ToRepeatMode() != initialRepeatMode.ToRepeatMode()),
                    Args = expectedRepeatMode.ToRepeatMode()
                }
            };

            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(expectedRepeatMode);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(initialPlaybackType != null),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(expectedPlaybackType != initialPlaybackType),
                    Value = expectedPlaybackType.ToString()
                }
            };

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(expectedPlaybackType);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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
            string initialSessionCapabilitiesSetting = GetPlaybackCapabilitiesString(mockPlaybackControls.Object);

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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialSessionCapabilitiesSetting
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackControls.SetupGet(mock => mock.IsPlayEnabled).Returns(isPlayPauseCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsNextEnabled).Returns(isNextPreviousCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsShuffleEnabled).Returns(isShuffleCapable);
            mockPlaybackControls.SetupGet(mock => mock.IsRepeatEnabled).Returns(isRepeatCapable);

            string expectedSessionCapabilitiesSetting = GetPlaybackCapabilitiesString(mockPlaybackControls.Object);
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(expectedSessionCapabilitiesSetting != initialSessionCapabilitiesSetting),
                    Value = expectedSessionCapabilitiesSetting
                }
            };

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedRepeatMode.ToRepeatMode()
                }
            };

            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.AutoRepeatMode).Returns(expectedRepeatMode);
            mockPlaybackInfo.SetupGet(mock => mock.IsShuffleActive).Returns(expectedShuffle);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackStatus).Returns(expectedPlaybackStatus);
            mockPlaybackInfo.SetupGet(mock => mock.PlaybackType).Returns(expectedPlaybackType);
            mockPlaybackControls.SetupGet(mock => mock.IsPlayEnabled).Returns(expectedIsPlayEnabled);

            string expectedSessionCapabilities = GetPlaybackCapabilitiesString(mockPlaybackControls.Object);
            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = expectedPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = expectedSessionCapabilities
                }
            };

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations
            {
                IsPlaying = new IsPlayingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedIsPlaying
                },
                Shuffle = new ShuffleChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedShuffle
                },
                RepeatMode = new RepeatModeChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Args = expectedRepeatMode.ToRepeatMode()
                }
            };

            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);

            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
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

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = initialPlaybackType.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);

            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = string.Empty
                }
            };

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "PlaybackInfoChanged")]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_NullSender_NoEventsRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "PlaybackInfoChanged")]
        public async Task WindowsAudioSource_OnPlaybackInfoChanged_SenderIsNotCurrentSession_NoEventsRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockCurrentSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSenderSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Theory]
        [Trait("Session", "PlaybackInfoChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newIsPlaybackPositionEnabled);

            var expectedPosition = initialPosition;
            if (!newIsPlaybackPositionEnabled)
            {
                initialTrackInfo.TrackLength = TimeSpan.Zero;
                expectedPosition = TimeSpan.Zero;
            }

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When((initialPosition != expectedPosition || newIsPlaybackPositionEnabled) && initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled),
                Args = expectedPosition
            };

            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once().When(initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled),
                Args = initialTrackInfo
            };

            var expectedSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once().When(initialIsPlaybackPositionEnabled != newIsPlaybackPositionEnabled),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.PlaybackInfoChanged += null, mockSession.Object, (PlaybackInfoChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }
        #endregion Session State - Playback Info Changed

        #region Session State - Timeline Properties Changed
        [Theory]
        [Trait("Session", "TimelinePropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(expectedInitialPosition != TimeSpan.Zero),
                Args = expectedInitialPosition
            };
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once().When(expectedInitialPosition != expectedNewPosition),
                Args = expectedNewPosition
            };
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newPlaybackPositionEnabled);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(newPosition);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "TimelinePropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPosition = TimeSpan.FromSeconds(1);
            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = expectedPosition
            };
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);            
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(expectedPosition);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "TimelinePropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPosition = TimeSpan.FromSeconds(1);
            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = expectedPosition
            };
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);
            mockTimelineProperties.SetupGet(mock => mock.Position).Returns(expectedPosition);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "TimelinePropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns((IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper)null);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSession.Object, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "TimelinePropertiesChanged")]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_NullSender_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.TimelinePropertiesChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "TimelinePropertiesChanged")]
        public async Task WindowsAudioSource_OnTimelinePropertiesChanged_SenderIsNotCurrentSession_NoEventRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockCurrentSession.Raise(mock => mock.TimelinePropertiesChanged += null, mockSenderSession.Object, (TimelinePropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }
        #endregion Session State - Timeline Properties Changed

        #region Session State - Media Properties Changed
        [Theory]
        [Trait("Session", "MediaPropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackControls.SetupGet(mock => mock.IsPlaybackPositionEnabled).Returns(newPlaybackPositionEnabled);
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);
            mockMediaProperties.SetupGet(mock => mock.Thumbnail).Returns(newAlbumArtStream);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var newTrackInfo = CreateNewTestTrackInfo();
            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.GetPlaybackInfo()).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper)null);

            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var newTrackInfo = CreateNewTestTrackInfo();
            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockPlaybackInfo.SetupGet(mock => mock.Controls).Returns((IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper)null);

            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var newTrackInfo = CreateNewTestTrackInfo();
            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = newTrackInfo
            };
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.GetTimelineProperties()).Returns((IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper)null);
            
            mockTimelineProperties.SetupGet(mock => mock.EndTime).Returns(newTrackInfo.TrackLength);
            mockMediaProperties.SetupGet(mock => mock.Title).Returns(newTrackInfo.TrackName);
            mockMediaProperties.SetupGet(mock => mock.AlbumTitle).Returns(newTrackInfo.Album);
            mockMediaProperties.SetupGet(mock => mock.Artist).Returns(newTrackInfo.Artist);

            // The reported track length should be zero if the playback position capability could not be determined
            newTrackInfo.TrackLength = TimeSpan.Zero;

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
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

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation
            {
                Invocations = Times.Once(),
                Args = initialTrackInfo
            };
            var initialSettingsChanged = new SettingChangedEventExpectations
            {
                CurrentSessionType = new CurrentSessionTypeSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = MediaPlaybackType.Music.ToString()
                },
                CurrentSessionCapabilities = new CurrentSessionCapabilitiesSettingChangedEventExpectation
                {
                    Invocations = Times.Once(),
                    Value = GetPlaybackCapabilitiesString(mockPlaybackControls.Object)
                }
            };

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            mockSession.Setup(mock => mock.TryGetMediaPropertiesAsync()).Returns(Task.FromResult((IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper)null).AsAsyncOperation());

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_NullSender_NoEventRaised()
        {
            var mockSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockSession.Raise(mock => mock.MediaPropertiesChanged += null, (IGlobalSystemMediaTransportControlsSessionWrapper)null, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }

        [Fact]
        [Trait("Session", "MediaPropertiesChanged")]
        public async Task WindowsAudioSource_OnMediaPropertiesChanged_SenderIsNotCurrentSession_NoEventRaised()
        {
            var mockCurrentSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSenderSession = new Mock<IGlobalSystemMediaTransportControlsSessionWrapper>();
            var mockSessionManager = new Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper>();
            mockSessionManager.Setup(mock => mock.GetCurrentSession()).Returns(mockCurrentSession.Object);
            _mockSessionManagerFactory.Setup(mock => mock.GetInstanceAsync()).ReturnsAsync(mockSessionManager.Object);

            var initialPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var initialTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var initialTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var initialSettingsChanged = new SettingChangedEventExpectations();

            var expectedPlaybackInfoChanged = new PlaybackInfoChangedEventExpectations();
            var expectedTrackProgressChanged = new TrackProgressChangedEventExpectation();
            var expectedTrackInfoChanged = new TrackInfoChangedEventExpectation();
            var expectedSettingsChanged = new SettingChangedEventExpectations();

            await ActivateAudioSourceAndVerifyEventsAsync(
                initialPlaybackInfoChanged,
                initialTrackProgressChanged,
                initialTrackInfoChanged,
                initialSettingsChanged);

            VerifyAllEvents(
                () => mockCurrentSession.Raise(mock => mock.MediaPropertiesChanged += null, mockSenderSession.Object, (MediaPropertiesChangedEventArgs)null),
                expectedPlaybackInfoChanged,
                expectedTrackProgressChanged,
                expectedTrackInfoChanged,
                expectedSettingsChanged);
        }
        #endregion Session State - Media Properties Changed

        #region Helpers - Mocks
        /// <summary>
        /// Creates a mock <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper"/> with properties
        /// set to return the provided values, and all remaining properties set to throw if they're used.
        /// </summary>
        /// <param name="isPlayEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlayEnabled"/>.
        /// </param>
        /// <param name="isPauseEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPauseEnabled"/>.
        /// </param>
        /// <param name="isPlayPauseToggleEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlayPauseToggleEnabled"/>.
        /// </param>
        /// <param name="isNextEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsNextEnabled"/>.
        /// </param>
        /// <param name="isPreviousEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPreviousEnabled"/>.
        /// </param>
        /// <param name="isPlaybackPositionEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/>.
        /// </param>
        /// <param name="isShuffleEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsShuffleEnabled"/>.
        /// </param>
        /// <param name="isRepeatEnabled">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsRepeatEnabled"/>.
        /// </param>
        /// <returns>A new playback controls mock.</returns>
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

        /// <summary>
        /// Creates a mock <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper"/> with properties
        /// set to return the provided values, and all remaining properties set to throw if they're used.
        /// </summary>
        /// <param name="controls">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.Controls"/>.
        /// </param>
        /// <param name="autoRepeatMode">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.AutoRepeatMode"/>.
        /// </param>
        /// <param name="isShuffleActive">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.IsShuffleActive"/>.
        /// </param>
        /// <param name="playbackStatus">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.PlaybackStatus"/>.
        /// </param>
        /// <param name="playbackType">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackInfoWrapper.PlaybackType"/>.
        /// </param>
        /// <returns>A new playback info mock.</returns>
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

        /// <summary>
        /// Creates a mock <see cref="IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper"/> with properties
        /// set to return the provided values, and all remaining properties set to throw if they're used.
        /// </summary>
        /// <param name="endTime">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.EndTime"/>.
        /// </param>
        /// <param name="position">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.Position"/>.
        /// </param>
        /// <returns>A new timeline properties mock.</returns>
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

        /// <summary>
        /// Creates a mock <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper"/>
        /// </summary>
        /// <param name="trackTitle">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.Title"/>.
        /// </param>
        /// <param name="albumTitle">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.AlbumTitle"/>.
        /// </param>
        /// <param name="trackArtist">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.Artist"/>.
        /// </param>
        /// <param name="playbackType">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.PlaybackType"/>.
        /// </param>
        /// <param name="thumbnailImageStreamRef">
        /// Value to be returned by <see cref="IGlobalSystemMediaTransportControlsSessionMediaPropertiesWrapper.Thumbnail"/>.
        /// </param>
        /// <returns>A new media properties mock.</returns>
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

        /// <summary>
        /// Creates a test <see cref="TrackInfoChangedEventArgs"/> for verifying the initial track info after activation.
        /// </summary>
        /// <returns>Test track info changed event args.</returns>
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

        /// <summary>
        /// Creates a test <see cref="TrackInfoChangedEventArgs"/> for verifying the new track info after it has changed.
        /// The values in the instance returned by this method are different from those in the instance returned by
        /// <see cref="CreateInitialTestTrackInfo"/>, with the exception of the album art.
        /// </summary>
        /// <returns>Test track info changed event args.</returns>
        public static TrackInfoChangedEventArgs CreateNewTestTrackInfo()
        {
            return new TrackInfoChangedEventArgs
            {
                TrackName = "Developers! Developers! Developers!",
                Album = "Now Playing",
                Artist = "Windows Audio Source",
                TrackLength = TimeSpan.FromMinutes(2),
                AlbumArt = null
            };
        }

        /// <summary>
        /// Composes string describing the session capabilities based on the given playback controls.
        /// The format of this value matches the format used by the <see cref="WindowsAudioSource.CurrentSessionCapabilities"/> setting.
        /// </summary>
        /// <param name="playbackControls">Playback controls to get the capabilities from.</param>
        /// <returns>String representation of the given playback controls.</returns>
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
        #endregion Helpers - Mocks

        #region Helpers - Assert/Verify
        /// <summary>
        /// Invokes <see cref="WindowsAudioSource.ActivateAsync"/> on the test audio source instance (<see cref="_audioSource"/>), and
        /// verifies that all provided event expectations are met.
        /// </summary>
        /// <param name="playbackInfoExpectations">
        /// Expectations for events resulting from the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// </param>
        /// <param name="trackProgressExpectation">
        /// Expectation for the <see cref="WindowsAudioSource.TrackProgressChanged"/> event.
        /// </param>
        /// <param name="trackInfoExpectation">
        /// Expectations for the <see cref="WindowsAudioSource.TrackInfoChanged"/> event.
        /// </param>
        /// <param name="settingChangedExpectations">
        /// Expectations for the <see cref="WindowsAudioSource.SettingChanged"/> event for all audio source settings.
        /// </param>
        /// <returns>A <see cref="Task"/> representing the operation of audio source activation and expectation verification.</returns>
        private async Task ActivateAudioSourceAndVerifyEventsAsync(
            PlaybackInfoChangedEventExpectations playbackInfoExpectations,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectations)
        {
            await VerifyAllEventsAsync(
                async () => await _audioSource.ActivateAsync(),
                playbackInfoExpectations,
                trackProgressExpectation,
                trackInfoExpectation,
                settingChangedExpectations,
                testCodeLogHeaderOverride: TestAudioSourceActivationLogHeader,
                testCodeLogFooterOverride: TestAudioSourceActivationLogFooter);

            // Calls to IsApiContractPresent should always happen at least once for activation,
            // with a second call possible for getting the audio source name.
            var expectedIsApiContractPresentInvocations = Times.Between(1, 2, Range.Inclusive);
            _mockApiInformationProvider.Verify(
                mock => mock.IsApiContractPresent(
                    It.Is<string>(contractName => contractName == "Windows.Foundation.UniversalApiContract"),
                    It.Is<ushort>(majorVersion => majorVersion == 7)),
                expectedIsApiContractPresentInvocations);
        }

        /// <summary>
        /// Invokes the given <paramref name="testCode"/> and verifies that all provided event expectations are met on the test audio source instance (<see cref="_audioSource"/>).
        /// </summary>
        /// <param name="testCode">
        /// Code to execute and verify expectations for.
        /// </param>
        /// <param name="playbackInfoExpectations">
        /// Expectations for events resulting from the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// </param>
        /// <param name="trackProgressExpectation">
        /// Expectation for the <see cref="WindowsAudioSource.TrackProgressChanged"/> event.
        /// </param>
        /// <param name="trackInfoExpectation">
        /// Expectations for the <see cref="WindowsAudioSource.TrackInfoChanged"/> event.
        /// </param>
        /// <param name="settingChangedExpectations">
        /// Expectations for the <see cref="WindowsAudioSource.SettingChanged"/> event for all audio source settings.
        /// </param>
        /// <param name="testCodeLogHeaderOverride">
        /// Optionally overrides the default log message printed before executing the test code.
        /// </param>
        /// <param name="testCodeLogFooterOverride">
        /// Optionally overrides the default log message printed after executing the test code.
        /// </param>
        /// <returns>A <see cref="Task"/> representing the operation of test code execution and expectation verification.</returns>
        private async Task VerifyAllEventsAsync(
            Func<Task> testCode,
            PlaybackInfoChangedEventExpectations playbackInfoExpectations,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectations,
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
                // Execute test code
                _output.WriteLine(testCodeLogHeaderOverride ?? TestCodeLogHeader);
                await testCode();
                _output.WriteLine(testCodeLogFooterOverride ?? TestCodeLogFooter);

                // Verify playback info events
                isPlayingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectations.IsPlaying.Args,
                    playbackInfoExpectations.IsPlaying.Invocations);

                shuffleChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectations.Shuffle.Args,
                    playbackInfoExpectations.Shuffle.Invocations);

                repeatModeChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: playbackInfoExpectations.RepeatMode.Args,
                    playbackInfoExpectations.RepeatMode.Invocations);

                // Verify track progress event
                trackProgressChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: trackProgressExpectation.Args,
                    trackProgressExpectation.Invocations);

                // Verify track info event
                trackInfoChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: trackInfoExpectation.Args,
                    trackInfoExpectation.Invocations,
                    new LambdaEqualityComparer<TrackInfoChangedEventArgs>(IsTrackInfoEqual));

                // Verify settings events and values
                settingChangedEventVerifier.WaitAndVerify(
                        expectedSender: _audioSource,
                        expectedArgs: settingChangedExpectations.CurrentSessionSource.Args,
                        settingChangedExpectations.CurrentSessionSource.Invocations,
                        new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectations.CurrentSessionSource.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectations.CurrentSessionSource.Value, _audioSource.CurrentSessionSource);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectations.SessionSourceDisallowList.Args,
                    settingChangedExpectations.SessionSourceDisallowList.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectations.SessionSourceDisallowList.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectations.SessionSourceDisallowList.Value, _audioSource.SessionSourceDisallowList);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectations.CurrentSessionType.Args,
                    settingChangedExpectations.CurrentSessionType.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectations.CurrentSessionType.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectations.CurrentSessionType.Value, _audioSource.CurrentSessionType);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectations.MusicSessionsOnly.Args,
                    settingChangedExpectations.MusicSessionsOnly.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectations.MusicSessionsOnly.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectations.MusicSessionsOnly.Value, _audioSource.MusicSessionsOnly);
                }

                settingChangedEventVerifier.WaitAndVerify(
                    expectedSender: _audioSource,
                    expectedArgs: settingChangedExpectations.CurrentSessionCapabilities.Args,
                    settingChangedExpectations.CurrentSessionCapabilities.Invocations,
                    new LambdaEqualityComparer<SettingChangedEventArgs>((expectedArgs, actualArgs) => expectedArgs.SettingName == actualArgs.SettingName));

                if (settingChangedExpectations.CurrentSessionCapabilities.Invocations != Times.Never())
                {
                    Assert.Equal(settingChangedExpectations.CurrentSessionCapabilities.Value, _audioSource.CurrentSessionCapabilities);
                }

                // Expect no other settings changed events to be raised
                settingChangedEventVerifier.WaitAndVerify(
                    (actualSender, actualSettingChangedArgs) =>
                        _audioSource == actualSender &&
                        settingChangedExpectations.CurrentSessionSource.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectations.SessionSourceDisallowList.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectations.CurrentSessionType.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectations.MusicSessionsOnly.Args.SettingName != actualSettingChangedArgs.SettingName &&
                        settingChangedExpectations.CurrentSessionCapabilities.Args.SettingName != actualSettingChangedArgs.SettingName,
                    Times.Never,
                    userContext: "Unexpected settings changed");
            }
        }

        /// <summary>
        /// Invokes the given <paramref name="testCode"/> and verifies that all provided event expectations are met.
        /// </summary>
        /// <remarks>
        /// This is the synchronous counterpart to <see cref="VerifyAllEventsAsync(Func{Task}, PlaybackInfoChangedEventExpectations, TrackProgressChangedEventExpectation, TrackInfoChangedEventExpectation, SettingChangedEventExpectations, string, string)"/>.
        /// </remarks>
        /// <param name="testCode">
        /// Code to execute and verify expectations for.
        /// </param>
        /// <param name="playbackInfoExpectations">
        /// Expectations for events resulting from the <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// </param>
        /// <param name="trackProgressExpectation">
        /// Expectation for the <see cref="WindowsAudioSource.TrackProgressChanged"/> event.
        /// </param>
        /// <param name="trackInfoExpectation">
        /// Expectations for the <see cref="WindowsAudioSource.TrackInfoChanged"/> event.
        /// </param>
        /// <param name="settingChangedExpectations">
        /// Expectations for the <see cref="WindowsAudioSource.SettingChanged"/> event for all audio source settings.
        /// </param>
        /// <param name="testCodeLogHeaderOverride">
        /// Optionally overrides the default log message printed before executing the test code.
        /// </param>
        /// <param name="testCodeLogFooterOverride">
        /// Optionally overrides the default log message printed after executing the test code.
        /// </param>
        private void VerifyAllEvents(
            Action testCode,
            PlaybackInfoChangedEventExpectations playbackInfoExpectations,
            TrackProgressChangedEventExpectation trackProgressExpectation,
            TrackInfoChangedEventExpectation trackInfoExpectation,
            SettingChangedEventExpectations settingChangedExpectations,
            string testCodeLogHeaderOverride = null,
            string testCodeLogFooterOverride = null)
        {
            VerifyAllEventsAsync(() =>
            {
                testCode();
                return Task.CompletedTask;
            },
            playbackInfoExpectations,
            trackProgressExpectation,
            trackInfoExpectation,
            settingChangedExpectations,
            testCodeLogHeaderOverride,
            testCodeLogFooterOverride)
                .GetAwaiter()
                .GetResult();
        }

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSessionManager">Mock session manager to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session manager events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session manager events.</param>
        private void VerifySessionManagerEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper> mockSessionManager, Func<Times> expectedAdds, Times expectedRemoves)
            => VerifySessionManagerEventSubscriptions(mockSessionManager, expectedAdds(), expectedRemoves);

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSessionManager">Mock session manager to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session manager events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session manager events.</param>
        private void VerifySessionManagerEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper> mockSessionManager, Times expectedAdds, Func<Times> expectedRemoves)
            => VerifySessionManagerEventSubscriptions(mockSessionManager, expectedAdds, expectedRemoves());

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSessionManager">Mock session manager to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session manager events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session manager events.</param>
        private void VerifySessionManagerEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper> mockSessionManager, Func<Times> expectedAdds, Func<Times> expectedRemoves)
            => VerifySessionManagerEventSubscriptions(mockSessionManager, expectedAdds(), expectedRemoves());

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionManagerWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSessionManager">Mock session manager to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session manager events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session manager events.</param>
        private void VerifySessionManagerEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionManagerWrapper> mockSessionManager, Times expectedAdds, Times expectedRemoves)
        {
            // CurrentSessionChanged
            mockSessionManager.VerifyAdd(
                mock => mock.CurrentSessionChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                expectedAdds);
            mockSessionManager.VerifyRemove(
                mock => mock.CurrentSessionChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, CurrentSessionChangedEventArgs>>(),
                expectedRemoves);

            // SessionsChanged
            mockSessionManager.VerifyAdd(
                mock => mock.SessionsChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                expectedAdds);
            mockSessionManager.VerifyRemove(
                mock => mock.SessionsChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionManagerWrapper, SessionsChangedEventArgs>>(),
                expectedRemoves);
        }

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSession">Mock session to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session events.</param>
        private void VerifySessionEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession, Func<Times> expectedAdds, Times expectedRemoves)
            => VerifySessionEventSubscriptions(mockSession, expectedAdds(), expectedRemoves);

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSession">Mock session to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session events.</param>
        private void VerifySessionEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession, Times expectedAdds, Func<Times> expectedRemoves)
            => VerifySessionEventSubscriptions(mockSession, expectedAdds, expectedRemoves());

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSession">Mock session to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session events.</param>
        private void VerifySessionEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession, Func<Times> expectedAdds, Func<Times> expectedRemoves)
            => VerifySessionEventSubscriptions(mockSession, expectedAdds(), expectedRemoves());

        /// <summary>
        /// Verifies that all events on the provided mock <see cref="IGlobalSystemMediaTransportControlsSessionWrapper"/> received
        /// the expected number event handler adds and removes.
        /// </summary>
        /// <param name="mockSession">Mock session to verify event subscriptions and unsubscriptions for.</param>
        /// <param name="expectedAdds">Number of times an event handler should be added to the session events.</param>
        /// <param name="expectedRemoves">Number of times an event handler should be removed from the session events.</param>
        private void VerifySessionEventSubscriptions(Mock<IGlobalSystemMediaTransportControlsSessionWrapper> mockSession, Times expectedAdds, Times expectedRemoves)
        {
            // PlaybackInfoChanged
            mockSession.VerifyAdd(
                mock => mock.PlaybackInfoChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                expectedAdds);
            mockSession.VerifyRemove(
                mock => mock.PlaybackInfoChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, PlaybackInfoChangedEventArgs>>(),
                expectedRemoves);

            // TimelinePropertiesChanged
            mockSession.VerifyAdd(
                mock => mock.TimelinePropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                expectedAdds);
            mockSession.VerifyRemove(
                mock => mock.TimelinePropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, TimelinePropertiesChangedEventArgs>>(),
                expectedRemoves);

            // MediaPropertiesChanged
            mockSession.VerifyAdd(
                mock => mock.MediaPropertiesChanged += It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                expectedAdds);
            mockSession.VerifyRemove(
                mock => mock.MediaPropertiesChanged -= It.IsAny<TypedEventHandler<IGlobalSystemMediaTransportControlsSessionWrapper, MediaPropertiesChangedEventArgs>>(),
                expectedRemoves);
        }

        /// <summary>
        /// Compares the given expected and actual <see cref="TrackInfoChangedEventArgs"/> for equality.
        /// </summary>
        /// <param name="expectedTrackInfo">Expected track info to compare.</param>
        /// <param name="actualTrackInfo">Actual track info to compare.</param>
        /// <returns>True if the track info is equal, false otherwise.</returns>
        private bool IsTrackInfoEqual(TrackInfoChangedEventArgs expectedTrackInfo, TrackInfoChangedEventArgs actualTrackInfo)
        {
            if (expectedTrackInfo == null && actualTrackInfo == null)
            {
                return true;
            }

            // If one track info is null and the other is non-nul then there's no need to compare anything else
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

            // Get the bytes from both album arts for comparison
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

            // If one album art is null and the other is non-null then there's no need to compare anything else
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
        #endregion Helpers - Assert/Verify

        #region Helpers - Test Cases
        /// <summary>
        /// Generates test cases for the <see cref="WindowsAudioSource.IsPlayingChanged"/> event as triggered by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// Test cases include all possible combinations of initial and expected <see cref="GlobalSystemMediaTransportControlsSessionPlaybackStatus"/> values.
        /// </summary>
        /// <returns>A <see cref="TheoryData{T1, T2}"/> containing the generated test cases.</returns>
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

        /// <summary>
        /// Generates test cases for the <see cref="WindowsAudioSource.RepeatModeChanged"/> event as triggered by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// Test cases include all possible combinations of initial and expected <see cref="MediaPlaybackAutoRepeatMode"/> values, including null.
        /// </summary>
        /// <returns>A <see cref="TheoryData{T1, T2}"/> containing the generated test cases.</returns>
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

        /// <summary>
        /// Generates test cases for the <see cref="WindowsAudioSource.CurrentSessionType"/> setting changing as triggered by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/> event.
        /// Test cases include all possible combinations of initial and expected <see cref="MediaPlaybackType"/> values, including null.
        /// </summary>
        /// <returns>A <see cref="TheoryData{T1, T2}"/> containing the generated test cases.</returns>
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

        /// <summary>
        /// Generates test cases for the <see cref="WindowsAudioSource.TrackProgressChanged"/> event as triggered by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.TimelinePropertiesChanged"/> event.
        /// Test cases include combinations of initial and expected values of <see cref="IGlobalSystemMediaTransportControlsSessionTimelinePropertiesWrapper.Position"/>,
        /// and initial and expected values of <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/>.
        /// </summary>
        /// <returns>A <see cref="TheoryData{T1, T2, T3, T4}"/> containing the generated test cases.</returns>
        public static TheoryData<TimeSpan, TimeSpan, bool, bool> TimelinePropertiesChangedTestCases()
        {
            var data = new TheoryData<TimeSpan, TimeSpan, bool, bool>
            {
                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), true, true },
                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), true, true },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), true, true },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), true, true },

                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), true, false },
                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), true, false },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), true, false },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), true, false },

                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), false, true },
                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), false, true },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), false, true },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), false, true },

                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(0), false, false },
                { TimeSpan.FromSeconds(0), TimeSpan.FromSeconds(1), false, false },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0), false, false },
                { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), false, false }
            };

            return data;
        }

        /// <summary>
        /// Generates test cases for the <see cref="WindowsAudioSource.TrackInfoChanged"/> event as triggered by the
        /// <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.MediaPropertiesChanged"/> event.
        /// Test cases include combinations of initial and expected values of <see cref="TrackInfoChangedEventArgs"/>,
        /// paths to the initial and expected album art to be included in the <see cref="TrackInfoChangedEventArgs"/>,
        /// and initial and expected values of <see cref="IGlobalSystemMediaTransportControlsSessionPlaybackControlsWrapper.IsPlaybackPositionEnabled"/>.
        /// </summary>
        /// <returns>A <see cref="TheoryData{T1, T2, T3, T4, T5, T6}"/> containing the generated test cases.</returns>
        public static TheoryData<TrackInfoChangedEventArgs, TrackInfoChangedEventArgs, string, string, bool, bool> MediaPropertiesChangedTestCases()
        {
            var data = new TheoryData<TrackInfoChangedEventArgs, TrackInfoChangedEventArgs, string, string, bool, bool>
            {
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, true, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, true, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, true, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, true, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, true, true },

                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, true, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, true, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, true, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, true, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, true, true },

                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, true, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, true, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, true, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, true, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, true, false },

                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, true, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, true, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, true, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, true, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, true, false },

                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, false, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, false, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, false, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, false, true },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, false, true },

                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, false, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, false, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, false, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, false, true },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, false, true },

                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, null, false, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), null, TestArtPath2, false, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, null, false, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath1, false, false },
                { CreateInitialTestTrackInfo(), CreateNewTestTrackInfo(), TestArtPath1, TestArtPath2, false, false },

                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, null, false, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), null, TestArtPath2, false, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, null, false, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath1, false, false },
                { CreateInitialTestTrackInfo(), CreateInitialTestTrackInfo(), TestArtPath1, TestArtPath2, false, false }
            };

            return data;
        }
        #endregion Helpers - Test Cases
    }
}
