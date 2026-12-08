using System.Collections.Generic;
using ManjarXBridge.Core.Games;
using ManjarXBridge.Core.Performance;

namespace ManjarXBridge.Configuration
{
    public sealed class AppSettings
    {
        public int SettingsVersion { get; set; } = 1;
        public string AppVersionAtLastSave { get; set; } = "0.1.1";

        public ThemeSettings Theme { get; set; } = new ThemeSettings();
        public string SelectedGameId { get; set; }
        public List<GameEntry> Games { get; set; } = new List<GameEntry>();
        public PerformanceSettings Performance { get; set; } = new PerformanceSettings();
        public LaunchSettings Launch { get; set; } = new LaunchSettings();
        public WindowSettings Window { get; set; } = new WindowSettings();
        public GeneralSettings General { get; set; } = new GeneralSettings();
        public CompatibilitySettings Compatibility { get; set; } = new CompatibilitySettings();
    }

    public sealed class ThemeSettings
    {
        public string WindowTheme { get; set; } = "Obsidian";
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

    /// <summary>Root folder where future compatibility/rendering engines will be placed.</summary>
    public sealed class CompatibilitySettings
    {
        public string EnginesRootPath { get; set; } = "";
    }
}
