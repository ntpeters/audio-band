using AudioBand.AudioSource;
using Moq;
using System;
using WindowsAudioSource.Wrappers;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations
{
    /// <summary>
    /// Describes an expectation for the invocations of the <see cref="IAudioSource.TrackProgressChanged"/> event
    /// resulting from <see cref="IGlobalSystemMediaTransportControlsSessionWrapper.TimelinePropertiesChanged"/>.
    /// </summary>
    public class TrackProgressChangedEventExpectation : EventExpectation<TimeSpan>
    {
        /// <summary>
        /// Instantiates a new <see cref="TrackProgressChangedEventExpectation"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public TrackProgressChangedEventExpectation() : base()
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="TrackProgressChangedEventExpectation"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public TrackProgressChangedEventExpectation(Times invocations, TimeSpan args) : base(invocations, args)
        {
        }
    }
}
