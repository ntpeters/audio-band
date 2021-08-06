using Moq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using Xunit;
using Xunit.Sdk;

namespace WindowsAudioSource.Test.Helpers.Events
{
    /// <summary>
    /// Verifies invocations for a given event.
    /// </summary>
    /// <remarks>
    /// This is similiar in concept to <see cref="Assert.Raises{T}(Action{EventHandler{T}}, Action{EventHandler{T}}, Action)"/>,
    /// but adds the ability to verify the event was raised a specific number of times.
    /// Usage is also similiar, but instead of providing the test code as a parameter it is simply wrapped in a <see langword="using"/>
    /// block for an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> along with a call to the desired verify method.
    /// </remarks>
    /// <typeparam name="TEventArgs">Type of args for the event.</typeparam>
    public class EventInvocationVerifier<TEventArgs> : IDisposable
    {
        private readonly ConcurrentBag<(object Sender, TEventArgs Args)> _invocations;
        private readonly EventHandler<TEventArgs> _onEventInvocationDelegate;
        private readonly Action<EventHandler<TEventArgs>> _eventUnsubscriberDelegate;
        private readonly AutoResetEvent _invocationEvent;
        private bool _isDisposed;

        /// <summary>
        /// The name of the event.
        /// </summary>
        public string EventName { get; }

        /// <summary>
        /// Instantiates a new <see cref="EventInvocationVerifier{TEventArgs}"/> for the event
        /// described by the given parameters.
        /// </summary>
        /// <param name="eventName">Name of the event.</param>
        /// <param name="eventSubscriberDelegate">Delegate to subscribe to the event handler.</param>
        /// <param name="eventUnsubscriberDelegate">Delegate to unsubscribe from the event handler.</param>
        public EventInvocationVerifier(string eventName, Action<EventHandler<TEventArgs>> eventSubscriberDelegate, Action<EventHandler<TEventArgs>> eventUnsubscriberDelegate)
        {
            EventName = eventName;
            _invocations = new ConcurrentBag<(object, TEventArgs)>();
            _invocationEvent = new AutoResetEvent(false);
            _onEventInvocationDelegate = (sender, args) =>
            {
                _invocations.Add((sender, args));
                _invocationEvent.Set();
            };
            eventSubscriberDelegate(_onEventInvocationDelegate);
            _eventUnsubscriberDelegate = eventUnsubscriberDelegate;
        }

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, Times times, IEqualityComparer<TEventArgs> equalityComparer, string userContext = "")
        {
            if (equalityComparer == null)
            {
                throw new ArgumentNullException(nameof(equalityComparer));
            }

            if (_invocations.Count() == 0 && times != Times.Never())
            {
                throw new AssertActualExpectedException(
                    expected: times,
                    actual: 0,
                    "No invocations for this event.\n" +
                    (string.IsNullOrWhiteSpace(userContext) ? string.Empty : $"Context: {userContext}") +
                    $"Event: {EventName}\n" +
                    $"ExpectedArgs: {expectedArgs}",
                    "Expected Times",
                    "Actual Times");
            }

            var expectedSenderInvocations = _invocations.Where(invocationArgs => invocationArgs.Sender == expectedSender);
            var expectedSenderInvocationCount = expectedSenderInvocations.Count();
            if (expectedSenderInvocationCount == 0 && times != Times.Never())
            {
                throw new AssertActualExpectedException(
                    expected: times,
                    actual: expectedSenderInvocationCount,
                    "No event invocations from the expected sender.\n" +
                    (string.IsNullOrWhiteSpace(userContext) ? string.Empty : $"Context: {userContext}") +
                    $"Event: {EventName}\n" +
                    $"ExpectedArgs: {expectedArgs}",
                    "Expected Times",
                    "Actual Times");
            }

            var actualArgsGroups = expectedSenderInvocations.GroupBy(invocationArgs => invocationArgs.Args, equalityComparer);
            var invocationCount = actualArgsGroups.Count(actualArgsGroup => equalityComparer.Equals(expectedArgs, actualArgsGroup.Key));
            if (!times.Validate(invocationCount))
            {
                throw new AssertActualExpectedException(
                    expected: times,
                    actual: invocationCount,
                    "No event invocation with the expected arguments was invoked the specified number of times.\n" +
                    (string.IsNullOrWhiteSpace(userContext) ? string.Empty : $"Context: {userContext}") +
                    $"Event: {EventName}\n" +
                    $"ExpectedArgs: {expectedArgs}\n" +
                    $"ActualArgs: {string.Join(", ", actualArgsGroups.Select(actualArgsGroup => $"[Args={{{actualArgsGroup.Key}}}; Count={actualArgsGroup.Count()}]"))}",
                    "Expected Times",
                    "Actual Times");
            }
        }

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, Func<Times> times, IEqualityComparer<TEventArgs> equalityComparer, string userContext = "")
            => Verify(expectedSender, expectedArgs, times(), equalityComparer, userContext);

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/> at least once.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, IEqualityComparer<TEventArgs> equalityComparer, string userContext = "")
            => Verify(expectedSender, expectedArgs, Times.AtLeastOnce, equalityComparer, userContext);

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, Times times, string userContext = "")
            => Verify(expectedSender, expectedArgs, times, EqualityComparer<TEventArgs>.Default, userContext);

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, Func<Times> times, string userContext = "") => Verify(expectedSender, expectedArgs, times(), userContext);

        /// <summary>
        /// Verifies that the event was invoked with the given <paramref name="expectedSender"/> and <paramref name="expectedArgs"/> at least once.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>.
        /// </exception>
        public void Verify(object expectedSender, TEventArgs expectedArgs, string userContext = "") => Verify(expectedSender, expectedArgs, Times.AtLeastOnce, userContext);

        /// <summary>
        /// Verifies that the event was invoked with arguments satisfying the given <paramref name="expression"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="times">Times that the event should be raised with arguments satisfying the given expression.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with arguments satisfying the <paramref name="expression"/>.
        /// </exception>
        public void Verify(Expression<Func<object, TEventArgs, bool>> expression, Times times, string userContext = "")
        {
            var invocationCount = _invocations.Count(invocationArgs => expression.Compile()(invocationArgs.Sender, invocationArgs.Args));
            if (!times.Validate(invocationCount))
            {
                throw new AssertActualExpectedException(
                    expected: times,
                    actual: invocationCount,
                    "No event invocation satisfying the given expression was invoked the specified number of times.\n" +
                    (string.IsNullOrWhiteSpace(userContext) ? string.Empty : $"Context: {userContext}") +
                    $"Event: {EventName}\n" +
                    $"Expression: {ExpressionBodyToString(expression)}",
                    "Expected Times",
                    "Actual Times");
            }
        }

        /// <summary>
        /// Verifies that the event was invoked with arguments satisfying the given <paramref name="expression"/>
        /// the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="times">Times that the event should be raised with arguments satisfying the given expression.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with arguments satisfying the <paramref name="expression"/>.
        /// </exception>
        public void Verify(Expression<Func<object, TEventArgs, bool>> expression, Func<Times> times, string userContext = "") => Verify(expression, times(), userContext);

        /// <summary>
        /// Verifies that the event was invoked with arguments satisfying the given <paramref name="expression"/> at least once.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with arguments satisfying the <paramref name="expression"/>.
        /// </exception>
        public void Verify(Expression<Func<object, TEventArgs, bool>> expression, string userContext = "") => Verify(expression, Times.AtLeastOnce, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, Times times, IEqualityComparer<TEventArgs> equalityComparer, int millisecondsTimeout = 1000, string userContext = "")
        {
            var timeLimit = DateTime.UtcNow.AddMilliseconds(millisecondsTimeout);
            while (DateTime.UtcNow < timeLimit &&
                !times.Validate(_invocations.Count(invocationArgs => expectedSender == invocationArgs.Sender && equalityComparer.Equals(expectedArgs, invocationArgs.Args))))
            {
                _invocationEvent.WaitOne(millisecondsTimeout);
            }

            Verify(expectedSender, expectedArgs, times, equalityComparer, userContext);
        }

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, Func<Times> times, IEqualityComparer<TEventArgs> equalityComparer, int millisecondsTimeout = 1000, string userContext = "")
            => WaitAndVerify(expectedSender, expectedArgs, times(), equalityComparer, millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> at least once.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="equalityComparer">Comparer used to compare the expected and actual arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, IEqualityComparer<TEventArgs> equalityComparer, int millisecondsTimeout = 1000, string userContext = "")
            => WaitAndVerify(expectedSender, expectedArgs, Times.AtLeastOnce, equalityComparer, millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, Times times, int millisecondsTimeout = 1000, string userContext = "")
            => WaitAndVerify(expectedSender, expectedArgs, times, EqualityComparer<TEventArgs>.Default, millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="times">Times that the event should be raised with the given sender and arguments.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, Func<Times> times, int millisecondsTimeout = 1000, string userContext = "")
            => WaitAndVerify(expectedSender, expectedArgs, times(), millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with the given <paramref name="expectedSender"/>
        /// and <paramref name="expectedArgs"/> at least once.
        /// </summary>
        /// <param name="expectedSender">Sender that the event should be raised with.</param>
        /// <param name="expectedArgs">Arguments that the event should be raised with.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with the specified <paramref name="expectedSender"/> and <paramref name="expectedArgs"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(object expectedSender, TEventArgs expectedArgs, int millisecondsTimeout = 1000, string userContext = "")
            => WaitAndVerify(expectedSender, expectedArgs, Times.AtLeastOnce, millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with arguments
        /// satisfying the given <paramref name="expression"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="times">Times that the event should be raised with arguments satisfying the given expression.</param>
        /// <param name="millisecondsTimeout">Number of milliseconds to wait for the event to be raised.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with arguments satisfying the <paramref name="expression"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(Expression<Func<object, TEventArgs, bool>> expression, Times times, int millisecondsTimeout = 1000, string userContext = "")
        {
            var timeLimit = DateTime.UtcNow.AddMilliseconds(millisecondsTimeout);
            while (DateTime.UtcNow < timeLimit &&
                !times.Validate(_invocations.Count(invocationArgs => expression.Compile()(invocationArgs.Sender, invocationArgs.Args))))
            {
                _invocationEvent.WaitOne(millisecondsTimeout);
            }

            Verify(expression, times, userContext);
        }

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with arguments
        /// satisfying the given <paramref name="expression"/> the specified number of <paramref name="times"/>.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="times">Times that the event should be raised with arguments satisfying the given expression.</param>
        /// <param name="millisecondsTimeout">Number of milliseconds to wait for the event to be raised.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised the expected number of <paramref name="times"/> with arguments satisfying the <paramref name="expression"/>
        /// within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(Expression<Func<object, TEventArgs, bool>> expression, Func<Times> times, int millisecondsTimeout = 1000, string userContext = "") => WaitAndVerify(expression, times(), millisecondsTimeout, userContext);

        /// <summary>
        /// Waits for up to the given <paramref name="millisecondsTimeout"/> to verify that the event was invoked with arguments
        /// satisfying the given <paramref name="expression"/> at least once.
        /// </summary>
        /// <param name="expression">Expression to evaluate with the invocation arguments.</param>
        /// <param name="millisecondsTimeout">Number of milliseconds to wait for the event to be raised.</param>
        /// <param name="userContext">Additional context provided by the user to include in the error message when verification fails.</param>
        /// <exception cref="AssertActualExpectedException">
        /// The event was not raised with arguments satisfying the <paramref name="expression"/> within the specified <paramref name="millisecondsTimeout"/>.
        /// </exception>
        public void WaitAndVerify(Expression<Func<object, TEventArgs, bool>> expression, int millisecondsTimeout = 1000, string userContext = "") => WaitAndVerify(expression, Times.AtLeastOnce, millisecondsTimeout, userContext);

        /// <inheritdoc cref="IDisposable.Dispose"/>
        /// <param name="disposing">True if this was called from <see cref="Dispose"/>.</param>
        /// <remarks>
        /// Also unsubscribes from the event handler referenced by the delegates this instances was created with.
        /// </remarks>
        protected virtual void Dispose(bool disposing)
        {
            if (!_isDisposed)
            {
                if (disposing)
                {
                    _eventUnsubscriberDelegate(_onEventInvocationDelegate);
                }

                _isDisposed = true;
            }
        }

        /// <inheritdoc cref="IDisposable.Dispose"/>
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Gets a more readable representation of the given expression to display to the user on verification failures.
        /// </summary>
        /// <param name="expression">Expression to convert to a string.</param>
        /// <returns>String representation of the given expression.</returns>
        private string ExpressionBodyToString<TExpressionDelegate>(Expression<TExpressionDelegate> expression)
        {
            var body = expression.Body.ToString();
            foreach (var parameter in expression.Parameters)
            {
                body = body.Replace($"{parameter.Name}.", $"{parameter.Type.Name}.");
            }

            return body.Replace("AndAlso", "&&").Replace("OrElse", "||");
        }
    }
}
