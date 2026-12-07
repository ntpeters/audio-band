using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations
{
    /// <summary>
    /// Describes an expectation for the number of invocations and arguments of an event.
    /// </summary>
    /// <typeparam name="TEventArgs">Type of the event arguments.</typeparam>
    public abstract class EventExpectation<TEventArgs>
    {
        /// <summary>
        /// The expected number of invocations of the event with the given <see cref="Args"/>.
        /// </summary>
        public Times Invocations { get; set; } = Times.Never();

        /// <summary>
        /// The expected arguments for the event to be invoked with.
        /// </summary>
        public TEventArgs Args { get; set; } = default;

        /// <summary>
        /// Instantiates a new <see cref="EventExpectation{TEventArgs}"/> with <see cref="Times.Never"/>
        /// invocations and a <see langword="default"/> value for arguments.
        /// </summary>
        public EventExpectation()
            : this(Times.Never(), default)
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="EventExpectation{TEventArgs}"/> with the given invocations and arguments.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="args">Arguments the event is expected to be invoked with.</param>
        public EventExpectation(Times invocations, TEventArgs args)
        {
            Invocations = invocations;
            Args = args;
        }
    }
}
