using AudioBand.AudioSource;
using Moq;

namespace WindowsAudioSource.Test.Helpers.Events.Expectations.Settings
{
    /// <summary>
    /// Describes an expectation for the invocations of <see cref="IAudioSource.SettingChanged"/> and value for a specific setting.
    /// </summary>
    /// <typeparam name="TSettingValue">Type of the setting value.</typeparam>
    public abstract class SettingChangedEventExpectation<TSettingValue> : EventExpectation<SettingChangedEventArgs>
    {
        /// <inheritdoc cref="EventExpectation{TEventArgs}.Args"/>
        /// <remarks>
        /// This property intentionally shadows the base implementation, while still deferring to the base implementation,
        /// in order to make the setter protected. We do this to prevent the caller from manually setting the args since the
        /// desired behavior is that the child implementation of this class would set the setting name in its constructor
        /// and create the <see cref="SettingChangedEventArgs"/> with that setting name to pass up to the base class.
        /// This should reduce confusion in usage between setting the <see cref="Args"/> and <see cref="Value"/> properties by removing the
        /// ability to manually set the args.
        /// </remarks>
        public new SettingChangedEventArgs Args { get => base.Args; protected set => base.Args = value; }

        /// <summary>
        /// The expected value of the setting after the event is invoked.
        /// </summary>
        public TSettingValue Value { get; set; }

        /// <summary>
        /// Instantiates a new <see cref="SettingChangedEventExpectation{TSettingValue}"/> with the given setting name,
        /// <see cref="Times.Never"/> invocations, and a <see langword="default"/> value.
        /// </summary>
        /// <param name="settingName">Name of the setting the event is expected to be invoked for.</param>
        public SettingChangedEventExpectation(string settingName)
            : this(settingName, Times.Never(), default)
        {
        }

        /// <summary>
        /// Instantiates a new <see cref="SettingChangedEventExpectation{TSettingValue}"/> with the given setting name, invocations, and value.
        /// </summary>
        /// /// <param name="settingName">Name of the setting the event is expected to be invoked for.</param>
        /// <param name="invocations">Number of times the event is expected to be invoked with the given <paramref name="args"/>.</param>
        /// <param name="value">Value the setting is expected to have after the event is invoked.</param>
        public SettingChangedEventExpectation(string settingName, Times invocations, TSettingValue value)
            : base(invocations, new SettingChangedEventArgs(settingName))
        {
            Value = value;
        }
    }
}
