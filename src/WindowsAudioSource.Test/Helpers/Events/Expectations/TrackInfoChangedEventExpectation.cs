using AudioBand.AudioSource;
using Moq;
using WindowsAudioSource.Wrappers;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations
{
    /// <summary>
    /// Describes an expectation for the invocations of the <see cref="IAudioSource.TrackInfoChanged"/> event
    /// resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.MediaPropertiesChanged"/>.
    /// </summary>
    public class TrackInfoChangedEventExpectation : EventExpectation<TrackInfoChangedEventArgs>
    {
        /// <summary>
        /// Instantiates a new <see cref="TrackInfoChangedEventExpectation"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public TrackInfoChangedEventExpectation() : base()
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="TrackInfoChangedEventExpectation"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public TrackInfoChangedEventExpectation(Times invocations, TrackInfoChangedEventArgs args) : base(invocations, args)
        {
        }
    }
}
