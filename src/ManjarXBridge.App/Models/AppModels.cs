using System;
using System.Windows;

namespace ManjarXBridge.App.Models
{
    public enum PageKind
    {
        Dashboard,
        GtaSetup,
        Runtime,
        Performance,
        Graphics,
        Logs,
        Settings,
        // Legacy v0.1 pages: kept compiled and functional, but no longer in the main
        // navigation. They stay reachable for compatibility with existing code paths.
        Library,
        SystemInfo,
        Compatibility
    }

    public enum StatusTone
    {
        Neutral,
        Accent,
        Success,
        Warning,
        Danger
    }

    /// <summary>Navigation rail item.</summary>
    public sealed class NavItem
    {
        public PageKind Kind { get; set; }
        public string Label { get; set; }
        public string IconKey { get; set; }
        public System.Windows.Media.Geometry Icon { get; set; }
        public string Tooltip { get; set; }
    }
}
