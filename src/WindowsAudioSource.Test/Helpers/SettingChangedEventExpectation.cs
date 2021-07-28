using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsAudioSource.Test.Helpers
{
    public class SettingChangedEventExpectation
    {
        private readonly Times _expectedCurrentSessionSourceChangedInvocations;
        private readonly Times _expectedSessionSourceDisallowListChangedInvocations;
        private readonly Times _expectedCurrentSessionTypeChangedInvocations;
        private readonly Times _expectedMusicSessionsOnlyChangedInvocations;
        private readonly Times _expectedCurrentSessionCapabilitiesChangedInvocations;

        public (string SettingName, Times ExpectedInvocations) CurrentSessionSource =>
            (SettingConstants.CurrentSessionSourceName, _expectedCurrentSessionSourceChangedInvocations);

        public (string SettingName, Times ExpectedInvocations) SessionSourceDisallowList =>
            (SettingConstants.SessionSourceDisallowListName, _expectedSessionSourceDisallowListChangedInvocations);

        public (string SettingName, Times ExpectedInvocations) CurrentSessionType =>
            (SettingConstants.CurrentSessionTypeName, _expectedCurrentSessionTypeChangedInvocations);

        public (string SettingName, Times ExpectedInvocations) MusicSessionsOnly =>
            (SettingConstants.MusicSessionsOnlyName, _expectedMusicSessionsOnlyChangedInvocations);

        public (string SettingName, Times ExpectedInvocations) CurrentSessionCapabilities =>
            (SettingConstants.CurrentSessionCapabilitiesName, _expectedCurrentSessionCapabilitiesChangedInvocations);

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
