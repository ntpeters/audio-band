using AudioBand.AudioSource;
using System;

namespace WindowsAudioSource.Test.Helpers
{
    public static class AudioSourceEventInvocationVerifierFactory
    {
        public static EventInvocationVerifier<SettingChangedEventArgs> CreateSettingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<SettingChangedEventArgs>(
                eventSubscriberDelegate => audioSource.SettingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.SettingChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<TrackInfoChangedEventArgs> CreateTrackInfoChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TrackInfoChangedEventArgs>(
                eventSubscriberDelegate => audioSource.TrackInfoChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackInfoChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<bool> CreateIsPlayingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                eventSubscriberDelegate => audioSource.IsPlayingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.IsPlayingChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<TimeSpan> CreateTrackProgressChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TimeSpan>(
                eventSubscriberDelegate => audioSource.TrackProgressChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackProgressChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<bool> CreateShuffleChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                eventSubscriberDelegate => audioSource.ShuffleChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.ShuffleChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<RepeatMode> CreateRepeatModeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<RepeatMode>(
                eventSubscriberDelegate => audioSource.RepeatModeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.RepeatModeChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<float> CreateVolumeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<float>(
                eventSubscriberDelegate => audioSource.VolumeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.VolumeChanged -= eventUnsubscriberDelegate);
        }
    }
}
