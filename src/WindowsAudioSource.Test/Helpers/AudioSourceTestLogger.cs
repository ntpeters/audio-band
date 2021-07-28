using AudioBand.AudioSource;
using System;
using Xunit.Abstractions;

namespace WindowsAudioSource.Test.Helpers
{
    public class AudioSourceTestLogger : IAudioSourceLogger
    {
        private enum Level
        {
            Debug,
            Info,
            Warn,
            Error
        }

        private readonly ITestOutputHelper _testOutput;

        public AudioSourceTestLogger(ITestOutputHelper testOutput)
        {
            _testOutput = testOutput ?? throw new ArgumentNullException(nameof(testOutput));
        }

        public void Debug(string message) => Log(Level.Debug, message);

        public void Debug(object value) => Log(Level.Debug, value?.ToString());

        public void Error(string message) => Log(Level.Error, message);

        public void Error(object value) => Log(Level.Error, value?.ToString());

        public void Info(string message) => Log(Level.Info, message);

        public void Info(object value) => Log(Level.Info, value?.ToString());

        public void Warn(string message) => Log(Level.Warn, message);

        public void Warn(object value) => Log(Level.Warn, value?.ToString());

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
