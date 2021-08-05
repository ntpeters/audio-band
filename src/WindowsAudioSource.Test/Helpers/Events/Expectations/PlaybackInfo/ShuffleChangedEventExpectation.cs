using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.PlaybackInfo
{
    /// <summary>
    /// Describes an expectation for the invocations of the <see cref="IAudioSource.ShuffleChanged"/> event.
    /// </summary>
    public class ShuffleChangedEventExpectation : EventExpectation<bool>
    {
        /// <summary>
        /// Instantiates a new <see cref="ShuffleChangedEventExpectation"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public ShuffleChangedEventExpectation() : base()
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="ShuffleChangedEventExpectation"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public ShuffleChangedEventExpectation(Times invocations, bool args) : base(invocations, args)
        {
        }
    }
}
