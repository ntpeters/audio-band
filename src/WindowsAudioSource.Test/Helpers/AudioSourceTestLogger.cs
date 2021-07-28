using AudioBand.AudioSource;
using System;
using Xunit.Abstractions;

namespace WindowsAudioSource.Test.Helpers
{
    /// <summary>
    /// Logger to allow capturing logs from an <see cref="IAudioSource"/> during testing and redirecting them to an instance of <see cref="ITestOutputHelper"/>.
    /// </summary>
    public class AudioSourceTestLogger : IAudioSourceLogger
    {
        /// <summary>
        /// The level a log message was written at.
        /// </summary>
        private enum Level
        {
            Debug,
            Info,
            Warn,
            Error
        }

        private readonly ITestOutputHelper _testOutput;

        /// <summary>
        /// Instantiates a new <see cref="AudioSourceTestLogger"/> with the provided <see cref="ITestOutputHelper"/>.
        /// </summary>
        /// <param name="testOutput">Test output to write logs to.</param>
        public AudioSourceTestLogger(ITestOutputHelper testOutput)
        {
            _testOutput = testOutput ?? throw new ArgumentNullException(nameof(testOutput));
        }

        /// <inheritdoc cref="IAudioSourceLogger.Debug(string)"/>
        public void Debug(string message) => Log(Level.Debug, message);

        /// <inheritdoc cref="IAudioSourceLogger.Debug(object)"/>
        public void Debug(object value) => Log(Level.Debug, value?.ToString());

        /// <inheritdoc cref="IAudioSourceLogger.Error(string)"/>
        public void Error(string message) => Log(Level.Error, message);

        /// <inheritdoc cref="IAudioSourceLogger.Error(object)"/>
        public void Error(object value) => Log(Level.Error, value?.ToString());

        /// <inheritdoc cref="IAudioSourceLogger.Info(string)"/>
        public void Info(string message) => Log(Level.Info, message);

        /// <inheritdoc cref="IAudioSourceLogger.Info(object)"/>
        public void Info(object value) => Log(Level.Info, value?.ToString());

        /// <inheritdoc cref="IAudioSourceLogger.Warn(string)"/>
        public void Warn(string message) => Log(Level.Warn, message);

        /// <inheritdoc cref="IAudioSourceLogger.Warn(object)"/>
        public void Warn(object value) => Log(Level.Warn, value?.ToString());

        /// <summary>
        /// Composes a log message including an audio source and level prefix of the same format of logs emitted by
        /// <see cref="IAudioSourceLogger"/> and writes it to the held <see cref="ITestOutputHelper"/> instance.
        /// </summary>
        /// <param name="level">Level the message was logged at.</param>
        /// <param name="message">Message to log.</param>
        private void Log(Level level, string message)
        {
            var logMessage = $"MockAudioSourceLogger|{level.ToString().ToUpper()}|{message}";
            try
            {
                _testOutput.WriteLine(logMessage);
            }
            catch (InvalidOperationException)
            {
                // Fallback for any logs written during test teardown, since ITestOutputHelper will throw when no test is active
                Console.WriteLine(logMessage);
            }
        }
    }
}
