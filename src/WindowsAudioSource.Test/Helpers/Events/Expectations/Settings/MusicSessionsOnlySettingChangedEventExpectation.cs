using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.Settings
{
    /// <summary>
    /// Describes an expectation for the invocations of <see cref="IAudioSource.SettingChanged"/> and value for the <see cref="WindowsAudioSource.MusicSessionsOnly"/> setting.
    /// </summary>
    public class MusicSessionsOnlySettingChangedEventExpectation : SettingChangedEventExpectation<bool>
    {
        /// <summary>
        /// Instantiates a new <see cref="MusicSessionsOnlySettingChangedEventExpectation"/> with
        /// <see cref="Times.Never"/> invocations and a <see langword="default"/> value.
        /// </summary>
        public MusicSessionsOnlySettingChangedEventExpectation()
            : base(SettingConstants.MusicSessionsOnlyName)
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="MusicSessionsOnlySettingChangedEventExpectation"/> with
        /// the given invocations and value.
        /// </summary>
        /// <param name="invocations">Number of times the event is expected to be invoked for this setting.</param>
        /// <param name="value">Value the setting is expected to have after the event is invoked.</param>
        public MusicSessionsOnlySettingChangedEventExpectation(Times invocations, bool value)
            : base(SettingConstants.MusicSessionsOnlyName, invocations, value)
        {
        }
    }
}
