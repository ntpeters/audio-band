using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.PlaybackInfo
{
    /// <summary>
    /// Describes an expectation for the invocations of the <see cref="IAudioSource.RepeatModeChanged"/> event.
    /// </summary>
    public class RepeatModeChangedEventExpectation : EventExpectation<RepeatMode>
    {
        /// <summary>
        /// Instantiates a new <see cref="RepeatModeChangedEventExpectation"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public RepeatModeChangedEventExpectation() : base()
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="RepeatModeChangedEventExpectation"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public RepeatModeChangedEventExpectation(Times invocations, RepeatMode args) : base(invocations, args)
        {
        }
    }
}
