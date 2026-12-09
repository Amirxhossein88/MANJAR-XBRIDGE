using ManjarXBridge.Logging;

namespace ManjarXBridge.Configuration
{
    /// <summary>
    /// Forward-compatible migration hook. Every version adds ordered, versioned
    /// transformations here instead of losing user data.
    /// </summary>
    public static class SettingsMigrator
    {
        public const int CurrentVersion = 3;

        public static AppSettings Migrate(AppSettings settings, ILogger logger)
        {
            if (settings == null)
            {
                return DefaultSettingsFactory.Create();
            }
            if (settings.SettingsVersion > CurrentVersion)
            {
                logger?.Warn("config", "Settings file was written by a newer version; loading with best effort.");
            }

            // v1 -> v2 (MANJAR XBRIDGE 0.1.x -> 0.2.0): GTA VI sections did not exist.
            // Newtonsoft keeps them at their C# defaults because the properties are
            // initialized inline; validate and repair defensively.
            if (settings.Gta == null)
            {
                settings.Gta = new GtaSettings();
            }
            if (settings.Benchmark == null)
            {
                settings.Benchmark = new BenchmarkSettings();
            }

            // v2 -> v3 (0.2.x -> 0.3.0): console experience sections did not exist.
            // Repair defensively the same way; users keep every v0.2.x value.
            if (settings.Audio == null)
            {
                settings.Audio = new AudioSettings();
            }
            if (settings.Experience == null)
            {
                settings.Experience = new ExperienceSettings();
            }

            // Clamp controller timing values written by hand or older tooling.
            settings.Experience.ControllerRepeatDelayMs = Clamp(settings.Experience.ControllerRepeatDelayMs, 120, 600, 350);
            settings.Experience.ControllerRepeatRateMs = Clamp(settings.Experience.ControllerRepeatRateMs, 60, 400, 170);
            settings.Audio.MasterVolume = Clamp(settings.Audio.MasterVolume, 0, 100, 70);
            settings.Audio.InterfaceVolume = Clamp(settings.Audio.InterfaceVolume, 0, 100, 80);
            settings.Audio.AmbientVolume = Clamp(settings.Audio.AmbientVolume, 0, 100, 35);

            settings.SettingsVersion = CurrentVersion;
            return settings;
        }

        private static int Clamp(int value, int min, int max, int fallback)
        {
            if (value < min || value > max)
            {
                return fallback;
            }
            return value;
        }
    }
}
