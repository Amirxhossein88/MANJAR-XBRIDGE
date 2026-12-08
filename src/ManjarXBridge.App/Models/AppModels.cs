using System;
using System.Windows;

namespace ManjarXBridge.App.Models
{
    public enum PageKind
    {
        Dashboard,
        Library,
        SystemInfo,
        Performance,
        Compatibility,
        Settings,
        Logs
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
