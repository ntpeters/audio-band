using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace WindowsAudioSource.Test.Helpers
{
    public class EventInvocationVerifier<TEventArgs> : IDisposable
    {
        private readonly IList<(object Sender, TEventArgs Args)> _invocations;
        private readonly EventHandler<TEventArgs> _onEventInvocationDelegate;
        private readonly Action<EventHandler<TEventArgs>> _eventUnsubscriberDelegate;
        private bool _isDisposed;

        public EventInvocationVerifier(Action<EventHandler<TEventArgs>> eventSubscriberDelegate, Action<EventHandler<TEventArgs>> eventUnsubscriberDelegate)
        {
            _invocations = new List<(object, TEventArgs)>();
            _onEventInvocationDelegate = (sender, args) => _invocations.Add((sender, args));
            eventSubscriberDelegate(_onEventInvocationDelegate);
            _eventUnsubscriberDelegate = eventUnsubscriberDelegate;
        }

        public void Verify(Func<object, TEventArgs, bool> expression, Times times)
        {
            var invocationCount = _invocations.Count(invocationArgs => expression(invocationArgs.Sender, invocationArgs.Args));
            Assert.True(
                times.Validate(invocationCount),
                "No event invocation satisfying the given expression was invoked the specified number of times.\n" +
                $"Expected Times: {times}\n" +
                $"Actual Times:   {invocationCount}");
        }

        public void Verify(Func<object, TEventArgs, bool> expression, Func<Times> times) => Verify(expression, times);

        public void Verify(Func<object, TEventArgs, bool> expression) => Verify(expression, Times.AtLeastOnce);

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

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
