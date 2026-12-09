using System;
using ManjarXBridge.App.Bootstrap;
using ManjarXBridge.App.Services;
using ManjarXBridge.Configuration;
using ManjarXBridge.Core.Mvvm;

namespace ManjarXBridge.App.ViewModels
{
    /// <summary>
    /// Two-way experience settings proxy: writes go straight to AppSettings.Experience
    /// and persist immediately, mirroring the audio proxy.
    /// </summary>
    public sealed class ExperienceSettingsProxy : ObservableObject
    {
        private readonly ExperienceSettings _settings;

        public ExperienceSettingsProxy(ExperienceSettings settings)
        {
            _settings = settings;
        }

        private void Changed([System.Runtime.CompilerServices.CallerMemberName] string name = null)
        {
            Raise(name);
            Motion.Apply(_settings);
            ServiceHub.Settings.Save(ServiceHub.Settings.Current);
        }

        public bool ReduceMotion
        {
            get => _settings.ReduceMotion;
            set { _settings.ReduceMotion = value; Changed(); }
        }

        public bool LowEndVisualMode
        {
            get => _settings.LowEndVisualMode;
            set { _settings.LowEndVisualMode = value; Changed(); }
        }

        public bool StartInConsoleMode
        {
            get => _settings.StartInConsoleMode;
            set { _settings.StartInConsoleMode = value; Changed(); }
        }

        public int ControllerRepeatDelayMs
        {
            get => _settings.ControllerRepeatDelayMs;
            set { _settings.ControllerRepeatDelayMs = value; Changed(); }
        }

        public int ControllerRepeatRateMs
        {
            get => _settings.ControllerRepeatRateMs;
            set { _settings.ControllerRepeatRateMs = value; Changed(); }
        }

        public bool ControllerVibrationEnabled
        {
            get => _settings.ControllerVibrationEnabled;
            set
            {
                _settings.ControllerVibrationEnabled = value;
                ServiceHub.Controller.VibrationEnabled = value;
                Changed();
            }
        }

        public string HeroBackgroundPath
        {
            get => _settings.HeroBackgroundPath;
            set { _settings.HeroBackgroundPath = value ?? ""; Changed(); }
        }
    }
}
