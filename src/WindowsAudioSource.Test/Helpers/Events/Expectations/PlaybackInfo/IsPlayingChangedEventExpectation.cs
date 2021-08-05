using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.PlaybackInfo
{
    /// <summary>
    /// Describes an expectation for the invocations of the <see cref="IAudioSource.IsPlayingChanged"/> event.
    /// </summary>
    public class IsPlayingChangedEventExpectation : EventExpectation<bool>
    {
        /// <summary>
        /// Instantiates a new <see cref="IsPlayingChangedEventExpectation"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public IsPlayingChangedEventExpectation() : base()
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="IsPlayingChangedEventExpectation"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public IsPlayingChangedEventExpectation(Times invocations, bool args) : base(invocations, args)
        {
        }
    }
}
