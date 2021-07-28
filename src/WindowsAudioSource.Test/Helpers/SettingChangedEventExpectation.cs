using Moq;

namespace WindowsAudioSource.Test.Helpers
{
    /// <summary>
    /// Defines an expectation for the number of times that the <see cref="WindowsAudioSource.SettingChanged"/>
    /// event should be raised for each of audio source settings.
    /// </summary>
    public class SettingChangedEventExpectation
    {
        private readonly Times _expectedCurrentSessionSourceChangedInvocations;
        private readonly Times _expectedSessionSourceDisallowListChangedInvocations;
        private readonly Times _expectedCurrentSessionTypeChangedInvocations;
        private readonly Times _expectedMusicSessionsOnlyChangedInvocations;
        private readonly Times _expectedCurrentSessionCapabilitiesChangedInvocations;

        /// <summary>
        /// Gets tuple containing the name and expected change invocations of <see cref="WindowsAudioSource.CurrentSessionSource"/>.
        /// </summary>
        public (string SettingName, Times ExpectedInvocations) CurrentSessionSource =>
            (SettingConstants.CurrentSessionSourceName, _expectedCurrentSessionSourceChangedInvocations);

        /// <summary>
        /// Gets tuple containing the name and expected change invocations of <see cref="WindowsAudioSource.SessionSourceDisallowList"/>.
        /// </summary>
        public (string SettingName, Times ExpectedInvocations) SessionSourceDisallowList =>
            (SettingConstants.SessionSourceDisallowListName, _expectedSessionSourceDisallowListChangedInvocations);

        /// <summary>
        /// Gets tuple containing the name and expected change invocations of <see cref="WindowsAudioSource.CurrentSessionType"/>.
        /// </summary>
        public (string SettingName, Times ExpectedInvocations) CurrentSessionType =>
            (SettingConstants.CurrentSessionTypeName, _expectedCurrentSessionTypeChangedInvocations);

        /// <summary>
        /// Gets tuple containing the name and expected change invocations of <see cref="WindowsAudioSource.MusicSessionsOnly"/>.
        /// </summary>
        public (string SettingName, Times ExpectedInvocations) MusicSessionsOnly =>
            (SettingConstants.MusicSessionsOnlyName, _expectedMusicSessionsOnlyChangedInvocations);

        /// <summary>
        /// Gets tuple containing the name and expected change invocations of <see cref="WindowsAudioSource.CurrentSessionCapabilities"/>.
        /// </summary>
        public (string SettingName, Times ExpectedInvocations) CurrentSessionCapabilities =>
            (SettingConstants.CurrentSessionCapabilitiesName, _expectedCurrentSessionCapabilitiesChangedInvocations);

        /// <summary>
        /// Instantiates a new <see cref="SettingChangedEventExpectation"/> with the given invocation expectations for each setting.
        /// </summary>
        /// <param name="currentSessionSourceChangedInvocations">
        /// Times that <see cref="WindowsAudioSource.CurrentSessionSource"/> should raise <see cref="WindowsAudioSource.SettingChanged"/>.
        /// </param>
        /// <param name="sessionSourceDisallowListChangedInvocations">
        /// Times that <see cref="WindowsAudioSource.SessionSourceDisallowList"/> should raise <see cref="WindowsAudioSource.SettingChanged"/>.
        /// </param>
        /// <param name="currentSessionTypeChangedInvocations">
        /// Times that <see cref="WindowsAudioSource.CurrentSessionType"/> should raise <see cref="WindowsAudioSource.SettingChanged"/>.
        /// </param>
        /// <param name="musicSessionsOnlyChangedInvocations">
        /// Times that <see cref="WindowsAudioSource.MusicSessionsOnly"/> should raise <see cref="WindowsAudioSource.SettingChanged"/>.
        /// </param>
        /// <param name="currentSessionCapabilitiesChangedInvocations">
        /// Times that <see cref="WindowsAudioSource.CurrentSessionCapabilities"/> should raise <see cref="WindowsAudioSource.SettingChanged"/>.
        /// </param>
        public SettingChangedEventExpectation(
            Times? currentSessionSourceChangedInvocations = null,
            Times? sessionSourceDisallowListChangedInvocations = null,
            Times? currentSessionTypeChangedInvocations = null,
            Times? musicSessionsOnlyChangedInvocations = null,
            Times? currentSessionCapabilitiesChangedInvocations = null)
        {
            _expectedCurrentSessionSourceChangedInvocations = currentSessionSourceChangedInvocations ?? Times.Never();
            _expectedSessionSourceDisallowListChangedInvocations = sessionSourceDisallowListChangedInvocations ?? Times.Never();
            _expectedCurrentSessionTypeChangedInvocations = currentSessionTypeChangedInvocations ?? Times.Never();
            _expectedMusicSessionsOnlyChangedInvocations = musicSessionsOnlyChangedInvocations ?? Times.Never();
            _expectedCurrentSessionCapabilitiesChangedInvocations = currentSessionCapabilitiesChangedInvocations ?? Times.Never();
        }
    }
}
