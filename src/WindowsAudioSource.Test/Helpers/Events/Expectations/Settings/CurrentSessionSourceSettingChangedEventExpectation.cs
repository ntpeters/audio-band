using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.Settings
{
    /// <summary>
    /// Describes an expectation for the invocations of <see cref="IAudioSource.SettingChanged"/> and value for the <see cref="WindowsAudioSource.CurrentSessionSource"/> setting.
    /// </summary>
    public class CurrentSessionSourceSettingChangedEventExpectation : SettingChangedEventExpectation<string>
    {
        /// <summary>
        /// Instantiates a new <see cref="CurrentSessionSourceSettingChangedEventExpectation"/> with
        /// <see cref="Times.Never"/> invocations and a <see langword="default"/> value.
        /// </summary>
        public CurrentSessionSourceSettingChangedEventExpectation()
            : base(SettingConstants.CurrentSessionSourceName)
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="CurrentSessionSourceSettingChangedEventExpectation"/> with
        /// the given invocations and value.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked for this setting.</param>
        /// <param name="value">Value the setting is expected to have after the event is invoked.</param>
        public CurrentSessionSourceSettingChangedEventExpectation(Times invocations, string value)
            : base(SettingConstants.CurrentSessionSourceName, invocations, value)
        {
        }
    }
}
