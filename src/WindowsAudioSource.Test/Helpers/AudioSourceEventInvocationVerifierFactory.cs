using AudioBand.AudioSource;
using System;

namespace WindowsAudioSource.Test.Helpers
{
    public static class AudioSourceEventInvocationVerifierFactory
    {
        public static EventInvocationVerifier<SettingChangedEventArgs> CreateSettingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<SettingChangedEventArgs>(
                nameof(audioSource.SettingChanged),
                eventSubscriberDelegate => audioSource.SettingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.SettingChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<TrackInfoChangedEventArgs> CreateTrackInfoChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TrackInfoChangedEventArgs>(
                nameof(audioSource.TrackInfoChanged),
                eventSubscriberDelegate => audioSource.TrackInfoChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackInfoChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<bool> CreateIsPlayingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                nameof(audioSource.IsPlayingChanged),
                eventSubscriberDelegate => audioSource.IsPlayingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.IsPlayingChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<TimeSpan> CreateTrackProgressChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TimeSpan>(
                nameof(audioSource.TrackProgressChanged),
                eventSubscriberDelegate => audioSource.TrackProgressChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackProgressChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<bool> CreateShuffleChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                nameof(audioSource.ShuffleChanged),
                eventSubscriberDelegate => audioSource.ShuffleChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.ShuffleChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<RepeatMode> CreateRepeatModeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<RepeatMode>(
                nameof(audioSource.RepeatModeChanged),
                eventSubscriberDelegate => audioSource.RepeatModeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.RepeatModeChanged -= eventUnsubscriberDelegate);
        }

        public static EventInvocationVerifier<float> CreateVolumeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<float>(
                nameof(audioSource.VolumeChanged),
                eventSubscriberDelegate => audioSource.VolumeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.VolumeChanged -= eventUnsubscriberDelegate);
        }
    }
}
