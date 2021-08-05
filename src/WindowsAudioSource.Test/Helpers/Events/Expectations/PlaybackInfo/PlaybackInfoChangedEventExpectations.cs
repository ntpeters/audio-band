using AudioBand.AudioSource;
using WindowsAudioSource.Wrappers;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.PlaybackInfo
{
    /// <summary>
    /// Describes the expectations for <see cref="IAudioSource"/> events resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/>.
    /// </summary>
    public class PlaybackInfoChangedEventExpectations
    {
        /// <summary>
        /// Expectation for the <see cref="IAudioSource.IsPlayingChanged"/> event resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/>.
        /// </summary>
        public IsPlayingChangedEventExpectation IsPlaying { get; set; } = new IsPlayingChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="IAudioSource.ShuffleChanged"/> event resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/>.
        /// </summary>
        public ShuffleChangedEventExpectation Shuffle { get; set; } = new ShuffleChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="IAudioSource.RepeatModeChanged"/> event resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.PlaybackInfoChanged"/>.
        /// </summary>
        public RepeatModeChangedEventExpectation RepeatMode { get; set; } = new RepeatModeChangedEventExpectation();
    }
}
