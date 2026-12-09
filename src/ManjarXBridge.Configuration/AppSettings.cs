using System;
using System.Collections.Generic;
using ManjarXBridge.Core.Games;
using ManjarXBridge.Core.Performance;

namespace ManjarXBridge.Configuration
{
    public sealed class AppSettings
    {
        public int SettingsVersion { get; set; } = 3;
        public string AppVersionAtLastSave { get; set; } = "0.3.0";

        public ThemeSettings Theme { get; set; } = new ThemeSettings();
        public string SelectedGameId { get; set; }
        public List<GameEntry> Games { get; set; } = new List<GameEntry>();
        public PerformanceSettings Performance { get; set; } = new PerformanceSettings();
        public LaunchSettings Launch { get; set; } = new LaunchSettings();
        public WindowSettings Window { get; set; } = new WindowSettings();
        public GeneralSettings General { get; set; } = new GeneralSettings();
        public CompatibilitySettings Compatibility { get; set; } = new CompatibilitySettings();

        /// <summary>v0.2.0: dedicated GTA VI configuration.</summary>
        public GtaSettings Gta { get; set; } = new GtaSettings();

        /// <summary>v0.2.0: benchmark configuration.</summary>
        public BenchmarkSettings Benchmark { get; set; } = new BenchmarkSettings();

        /// <summary>v0.3.0: console experience - sound design configuration.</summary>
        public AudioSettings Audio { get; set; } = new AudioSettings();

        /// <summary>v0.3.0: console experience - motion and controller configuration.</summary>
        public ExperienceSettings Experience { get; set; } = new ExperienceSettings();
    }

    /// <summary>
    /// v0.3.0 audio interaction tokens. All sounds are original WAV files generated
    /// by the project build tooling (see docs/AUDIO-LICENSING.md); no copyrighted
    /// PlayStation/Xbox/Steam/GTA audio is used.
    /// </summary>
    public sealed class AudioSettings
    {
        /// <summary>Master volume 0-100.</summary>
        public int MasterVolume { get; set; } = 70;
        /// <summary>Interface sound volume 0-100.</summary>
        public int InterfaceVolume { get; set; } = 80;
        /// <summary>Ambient background audio volume 0-100.</summary>
        public int AmbientVolume { get; set; } = 35;
        /// <summary>Mutes everything immediately (soft mute, settings are preserved).</summary>
        public bool MuteAll { get; set; }
        /// <summary>Enables interface sound effects (focus, select, back, warnings...).</summary>
        public bool EnableInterfaceSounds { get; set; } = true;
        /// <summary>Enables the optional ambient background loop (off by default on low-end systems).</summary>
        public bool EnableAmbientAudio { get; set; }
    }

    /// <summary>v0.3.0 console experience behaviour.</summary>
    public sealed class ExperienceSettings
    {
        /// <summary>Scales all UI animations down to near-instant motion.</summary>
        public bool ReduceMotion { get; set; }
        /// <summary>Reduces visual effects (blurs, looping glows, ambient audio) for low-end systems.</summary>
        public bool LowEndVisualMode { get; set; }
        /// <summary>Starts in borderless console (fullscreen) mode.</summary>
        public bool StartInConsoleMode { get; set; }
        /// <summary>Initial repeat delay for held controller directions, in milliseconds (120-600).</summary>
        public int ControllerRepeatDelayMs { get; set; } = 350;
        /// <summary>Repeat rate for held controller directions, in milliseconds (60-400).</summary>
        public int ControllerRepeatRateMs { get; set; } = 170;
        /// <summary>Short rumble on selection when the controller supports vibration.</summary>
        public bool ControllerVibrationEnabled { get; set; } = true;
        /// <summary>User-selected hero background image (absolute path). Empty = built-in MANJAR artwork.</summary>
        public string HeroBackgroundPath { get; set; } = "";
    }

    public sealed class ThemeSettings
    {
        public string WindowTheme { get; set; } = "Nebula";
        public string Accent { get; set; } = "VioletPulse";
    }

    public sealed class LaunchSettings
    {
        public string DefaultArguments { get; set; } = "";
        public bool AlwaysUseExeDirectory { get; set; } = true;
        public string CustomWorkingDirectory { get; set; } = "";
    }

    public sealed class WindowSettings
    {
        public double Width { get; set; } = 1280;
        public double Height { get; set; } = 800;
        public double? Left { get; set; }
        public double? Top { get; set; }
        public bool IsMaximized { get; set; }
        public bool RememberBounds { get; set; } = true;
    }

    public sealed class GeneralSettings
    {
        public bool AutoDetectOnStart { get; set; } = true;
        public bool AutoSelectFirstGame { get; set; } = true;
        public bool LiveLogTail { get; set; } = true;
    }

    /// <summary>Root folder where compatibility/rendering engines are placed.</summary>
    public sealed class CompatibilitySettings
    {
        public string EnginesRootPath { get; set; } = "";
    }

    /// <summary>
    /// Dedicated GTA VI configuration. The game folder points at the user's own
    /// authorized installation; MANJAR never downloads, modifies or distributes game files.
    /// </summary>
    public sealed class GtaSettings
    {
        /// <summary>User-selected GTA VI installation folder containing game_scarlett_master.exe.</summary>
        public string GameFolder { get; set; } = "";
        /// <summary>The official game executable name documented by the upstream runtime.</summary>
        public const string GameExecutableName = "game_scarlett_master.exe";
        /// <summary>Installed Old Wolf version as detected (informational mirror of the provider state).</summary>
        public string InstalledRuntimeVersion { get; set; } = "";
        /// <summary>Path where the runtime was installed (empty = use the default engines directory).</summary>
        public string RuntimeInstallPath { get; set; } = "";
        /// <summary>Automatically ask upstream once per session whether a newer Old Wolf exists.</summary>
        public bool CheckRuntimeUpdatesOnStart { get; set; } = false;
        /// <summary>Warn before launching when the memory advisor reports insufficient headroom.</summary>
        public bool WarnOnLowMemoryBeforeLaunch { get; set; } = true;
        /// <summary>Selected GTA optimization profile id (rx580-performance / rx580-balanced / rx580-custom).</summary>
        public string SelectedGtaProfile { get; set; } = "rx580-performance";
        /// <summary>Stored graphics configurations, one per runtime version (honest handoff: applied by the user in Old Wolf).</summary>
        public List<GtaGraphicsProfile> GraphicsProfiles { get; set; } = new List<GtaGraphicsProfile>();
    }

    /// <summary>
    /// One stored graphics configuration for the external runtime. These values are stored
    /// configuration only: MANJAR never writes to Old Wolf's own settings files - the user
    /// applies them in the Old Wolf launcher (honest handoff).
    /// </summary>
    public sealed class GtaGraphicsProfile
    {
        public string Id { get; set; } = "custom-1";
        public string DisplayName { get; set; } = "Custom profile";
        /// <summary>Old Wolf version this configuration was stored for, e.g. "0.3.4".</summary>
        public string RuntimeVersion { get; set; } = "";
        /// <summary>Output window resolution: "1280x720", "1664x936" or "1920x1080" (verified upstream options).</summary>
        public string OutputResolution { get; set; } = "1280x720";
        /// <summary>Graphics quality profile: "Performance", "Balanced" or "Native" (verified upstream options).</summary>
        public string GraphicsProfile { get; set; } = "Performance";
        /// <summary>Upscaler: "Title23", "TitleNative" or "Fsr" (FSR only when the runtime documents it).</summary>
        public string Upscaler { get; set; } = "Title23";
        /// <summary>Frame generation: "Off", "2x" or "3x" (runtime >= 0.3.1 only; always explicit opt-in).</summary>
        public string FrameGeneration { get; set; } = "Off";
        /// <summary>Where frame generation runs (v0.3.1+): "Auto", "Igpu" or "Gpu".</summary>
        public string FrameGenerationTarget { get; set; } = "Auto";
    }

    public sealed class BenchmarkSettings
    {
        /// <summary>Seconds skipped at the start of each benchmark (shader compilation warm-up).</summary>
        public int WarmupSeconds { get; set; } = 30;
        /// <summary>Default measured duration in seconds.</summary>
        public int DurationSeconds { get; set; } = 120;
        /// <summary>User-provided PresentMon.exe path (optional; official MIT tool by Intel).</summary>
        public string PresentMonPath { get; set; } = "";
        /// <summary>When true PresentMon is started elevated via UAC consent for name-based targeting.</summary>
        public bool ElevatePresentMon { get; set; } = true;
        /// <summary>Selected benchmark profile id.</summary>
        public string SelectedBenchmarkProfile { get; set; } = "720p-performance";
    }

    public sealed class PerformanceSettings
    {
        public PerformanceProfileKind SelectedProfile { get; set; } = PerformanceProfileKind.Balanced;
    }
}
