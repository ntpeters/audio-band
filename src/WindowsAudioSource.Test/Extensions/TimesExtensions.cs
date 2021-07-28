using Moq;
using System;

namespace WindowsAudioSource.Test.Extensions
{
    public static class TimesExtensions
    {
        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <returns>The specified number of times if the condition is true; otherwise <see cref="Times.Never"/>.</returns>
        public static Times When(this Times times, Func<bool> condition)
        {
            return When(times, condition());
        }

        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <returns>The specified number of times if the condition is true; otherwise <see cref="Times.Never"/>.</returns>
        public static Times When(this Times times, bool condition)
        {
            return WhenOrDefault(times, condition, Times.Never);
        }

        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true, or the given
        /// <paramref name="defaultTimes"/> value when false.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <param name="defaultTimes">Default times that the method should be invoked when the condition is false.</param>
        /// <returns>The specified number of times if the condition is true; otherwise the given default value.</returns>
        public static Times WhenOrDefault(this Times times, Func<bool> condition, Func<Times> defaultTimes)
        {
            return WhenOrDefault(times, condition(), defaultTimes());
        }

        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true, or the given
        /// <paramref name="defaultTimes"/> value when false.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <param name="defaultTimes">Default times that the method should be invoked when the condition is false.</param>
        /// <returns>The specified number of times if the condition is true; otherwise the given default value.</returns>
        public static Times WhenOrDefault(this Times times, Func<bool> condition, Times defaultTimes)
        {
            return WhenOrDefault(times, condition(), defaultTimes);
        }

        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true, or the given
        /// <paramref name="defaultTimes"/> value when false.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <param name="defaultTimes">Default times that the method should be invoked when the condition is false.</param>
        /// <returns>The specified number of times if the condition is true; otherwise the given default value.</returns>
        public static Times WhenOrDefault(this Times times, bool condition, Func<Times> defaultTimes)
        {
            return WhenOrDefault(times, condition, defaultTimes());
        }

        /// <summary>
        /// Specifies that a mocked method should be invoked this number of <paramref name="times"/>
        /// only when the provided <paramref name="condition"/> evaluates to true, or the given
        /// <paramref name="defaultTimes"/> value when false.
        /// </summary>
        /// <param name="times">Times that the method should be invoked when the condition is true.</param>
        /// <param name="condition">Condindition to evaluate.</param>
        /// <param name="defaultTimes">Default times that the method should be invoked when the condition is false.</param>
        /// <returns>The specified number of times if the condition is true; otherwise the given default value.</returns>
        public static Times WhenOrDefault(this Times times, bool condition, Times defaultTimes)
        {
            return condition ? times : defaultTimes;
        }
    }
}
