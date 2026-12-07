namespace WindowsAudioSource.Test.Helpers.Events.Expectations.Settings
{
    /// <summary>
    /// Describes the expectations for the <see cref="WindowsAudioSource.SettingChanged"/> event for each of the settings on that audio source.
    /// </summary>
    public class SettingChangedEventExpectations
    {
        /// <summary>
        /// Expectation for the <see cref="WindowsAudioSource.SettingChanged"/> from the <see cref="WindowsAudioSource.CurrentSessionCapabilities"/> setting.
        /// </summary>
        public CurrentSessionCapabilitiesSettingChangedEventExpectation CurrentSessionCapabilities { get; set; } = new CurrentSessionCapabilitiesSettingChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="WindowsAudioSource.SettingChanged"/> from the <see cref="WindowsAudioSource.CurrentSessionSource"/> setting.
        /// </summary>
        public CurrentSessionSourceSettingChangedEventExpectation CurrentSessionSource { get; set; } = new CurrentSessionSourceSettingChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="WindowsAudioSource.SettingChanged"/> from the <see cref="WindowsAudioSource.CurrentSessionType"/> setting.
        /// </summary>
        public CurrentSessionTypeSettingChangedEventExpectation CurrentSessionType { get; set; } = new CurrentSessionTypeSettingChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="WindowsAudioSource.SettingChanged"/> from the <see cref="WindowsAudioSource.MusicSessionsOnly"/> setting.
        /// </summary>
        public MusicSessionsOnlySettingChangedEventExpectation MusicSessionsOnly { get; set; } = new MusicSessionsOnlySettingChangedEventExpectation();

        /// <summary>
        /// Expectation for the <see cref="WindowsAudioSource.SettingChanged"/> from the <see cref="WindowsAudioSource.SessionSourceDisallowList"/> setting.
        /// </summary>
        public SessionSourceDisallowListSettingChangedEventExpectation SessionSourceDisallowList { get; set; } = new SessionSourceDisallowListSettingChangedEventExpectation();
    }
}
