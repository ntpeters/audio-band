using AudioBand.AudioSource;
using System;

namespace WindowsAudioSource.Test.Helpers.Events
{
    /// <summary>
    /// Creates instancs of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource"/> events.
    /// </summary>
    public static class AudioSourceEventInvocationVerifierFactory
    {
        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.SettingChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.SettingChanged"/>.</returns>
        public static EventInvocationVerifier<SettingChangedEventArgs> CreateSettingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<SettingChangedEventArgs>(
                nameof(audioSource.SettingChanged),
                eventSubscriberDelegate => audioSource.SettingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.SettingChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.TrackInfoChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.TrackInfoChanged"/>.</returns>
        public static EventInvocationVerifier<TrackInfoChangedEventArgs> CreateTrackInfoChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TrackInfoChangedEventArgs>(
                nameof(audioSource.TrackInfoChanged),
                eventSubscriberDelegate => audioSource.TrackInfoChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackInfoChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.IsPlayingChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.IsPlayingChanged"/>.</returns>
        public static EventInvocationVerifier<bool> CreateIsPlayingChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                nameof(audioSource.IsPlayingChanged),
                eventSubscriberDelegate => audioSource.IsPlayingChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.IsPlayingChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.TrackProgressChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.TrackProgressChanged"/>.</returns>
        public static EventInvocationVerifier<TimeSpan> CreateTrackProgressChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<TimeSpan>(
                nameof(audioSource.TrackProgressChanged),
                eventSubscriberDelegate => audioSource.TrackProgressChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.TrackProgressChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.ShuffleChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.ShuffleChanged"/>.</returns>
        public static EventInvocationVerifier<bool> CreateShuffleChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<bool>(
                nameof(audioSource.ShuffleChanged),
                eventSubscriberDelegate => audioSource.ShuffleChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.ShuffleChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.RepeatModeChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.RepeatModeChanged"/>.</returns>
        public static EventInvocationVerifier<RepeatMode> CreateRepeatModeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<RepeatMode>(
                nameof(audioSource.RepeatModeChanged),
                eventSubscriberDelegate => audioSource.RepeatModeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.RepeatModeChanged -= eventUnsubscriberDelegate);
        }

        /// <summary>
        /// Creates an instance of <see cref="EventInvocationVerifier{TEventArgs}"/> for <see cref="IAudioSource.VolumeChanged"/>.
        /// </summary>
        /// <param name="audioSource">Audio source instance to subscribe to the event on.</param>
        /// <returns>An event verifier for <see cref="IAudioSource.VolumeChanged"/>.</returns>
        public static EventInvocationVerifier<float> CreateVolumeChangedVerifier(IAudioSource audioSource)
        {
            return new EventInvocationVerifier<float>(
                nameof(audioSource.VolumeChanged),
                eventSubscriberDelegate => audioSource.VolumeChanged += eventSubscriberDelegate,
                eventUnsubscriberDelegate => audioSource.VolumeChanged -= eventUnsubscriberDelegate);
        }
    }
}
