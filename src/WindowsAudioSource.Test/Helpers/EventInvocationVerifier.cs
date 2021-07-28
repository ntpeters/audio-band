using Moq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;

namespace WindowsAudioSource.Test.Helpers
{
    public class EventInvocationVerifier<TEventArgs> : IDisposable
    {
        private readonly ConcurrentBag<(object Sender, TEventArgs Args)> _invocations;
        private readonly EventHandler<TEventArgs> _onEventInvocationDelegate;
        private readonly Action<EventHandler<TEventArgs>> _eventUnsubscriberDelegate;
        private readonly AutoResetEvent _invocationEvent;
        private bool _isDisposed;

        public string EventName { get; }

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

        public void Verify(Func<object, TEventArgs, bool> expression, Times times)
        {
            var invocationCount = _invocations.Count(invocationArgs => expression(invocationArgs.Sender, invocationArgs.Args));
            Assert.True(
                times.Validate(invocationCount),
                "No event invocation satisfying the given expression was invoked the specified number of times.\n" +
                $"Event: {EventName}\n" +
                $"Expected Times: {times}\n" +
                $"Actual Times:   {invocationCount}");
        }

        public void Verify(Func<object, TEventArgs, bool> expression, Func<Times> times) => Verify(expression, times());

        public void Verify(Func<object, TEventArgs, bool> expression) => Verify(expression, Times.AtLeastOnce);

        public void WaitAndVerify(Func<object, TEventArgs, bool> expression, Times times, int millisecondsTimeout = 5000)
        {
            var timeLimit = DateTime.UtcNow.AddMilliseconds(millisecondsTimeout);
            while (DateTime.UtcNow < timeLimit &&
                !times.Validate(_invocations.Count(invocationArgs => expression(invocationArgs.Sender, invocationArgs.Args))))
            {
                _invocationEvent.WaitOne(millisecondsTimeout);
            }

            Verify(expression, times);
        }

        public void WaitAndVerify(Func<object, TEventArgs, bool> expression, Func<Times> times, int millisecondsTimeout = 5000) => WaitAndVerify(expression, times(), millisecondsTimeout);

        public void WaitAndVerify(Func<object, TEventArgs, bool> expression, int millisecondsTimeout = 5000) => WaitAndVerify(expression, Times.AtLeastOnce, millisecondsTimeout);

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
