using Moq;
using System;

namespace WindowsAudioSource.Test.Helpers
{
    public static class TimesExtensions
    {
        public static Times When(this Times times, Func<bool> condition)
        {
            return When(times, condition());
        }

        public static Times When(this Times times, bool condition)
        {
            return WhenOrDefault(times, condition, Times.Never);
        }

        public static Times WhenOrDefault(this Times times, Func<bool> condition, Func<Times> defaultTimes)
        {
            return WhenOrDefault(times, condition(), defaultTimes());
        }

        public static Times WhenOrDefault(this Times times, Func<bool> condition, Times defaultTimes)
        {
            return WhenOrDefault(times, condition(), defaultTimes);
        }

        public static Times WhenOrDefault(this Times times, bool condition, Func<Times> defaultTimes)
        {
            return WhenOrDefault(times, condition, defaultTimes());
        }

        public static Times WhenOrDefault(this Times times, bool condition, Times defaultTimes)
        {
            return condition ? times : defaultTimes;
        }
    }
}
