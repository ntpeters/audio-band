using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.Settings
{
    /// <summary>
    /// Describes an expectation for the invocations of <see cref="IAudioSource.SettingChanged"/> and value for the <see cref="WindowsAudioSource.CurrentSessionType"/> setting.
    /// </summary>
    public class CurrentSessionTypeSettingChangedEventExpectation : SettingChangedEventExpectation<string>
    {
        /// <summary>
        /// Instantiates a new <see cref="CurrentSessionTypeSettingChangedEventExpectation"/> with
        /// <see cref="Times.Never"/> invocations and a <see langword="default"/> value.
        /// </summary>
        public CurrentSessionTypeSettingChangedEventExpectation()
            : base(SettingConstants.CurrentSessionTypeName)
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="CurrentSessionTypeSettingChangedEventExpectation"/> with
        /// the given invocations and value.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked for this setting.</param>
        /// <param name="value">Value the setting is expected to have after the event is invoked.</param>
        public CurrentSessionTypeSettingChangedEventExpectation(Times invocations, string value)
            : base(SettingConstants.CurrentSessionTypeName, invocations, value)
        {
        }
    }
}
