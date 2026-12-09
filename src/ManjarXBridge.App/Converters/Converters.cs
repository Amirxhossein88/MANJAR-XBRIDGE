using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManjarXBridge.Core.Detection;
using ManjarXBridge.Core.Helpers;
using ManjarXBridge.GtaSupport.Gpu;
using ManjarXBridge.GtaSupport.GtaGame;
using ManjarXBridge.GtaSupport.Runtime;

namespace ManjarXBridge.App.Converters
{
    public sealed class BoolToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is bool b && b;
            if (Invert)
            {
                flag = !flag;
            }
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is Visibility v && v == Visibility.Visible;
    }

    public sealed class NullToCollapsedConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var isNull = value == null;
            if (Invert)
            {
                isNull = !isNull;
            }
            return isNull ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Formats byte counts into human-readable strings ("16 GB").</summary>
    public sealed class BytesToHumanConverter : IValueConverter
    {
        public bool GigabytesOnly { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is long l)
            {
                return GigabytesOnly ? ByteFormatter.FormatGigabytes(l) : ByteFormatter.FormatBytes(l);
            }
            if (value is double d && d > 0)
            {
                return ByteFormatter.FormatBytes((long)d);
            }
            return "Unknown";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>double? percent -> "62%" or "N/A".</summary>
    public sealed class PercentTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double d && d >= 0)
            {
                return Math.Round(d) + "%";
            }
            return "N/A";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>ConfidenceLevel -> brush used by the confidence chip.</summary>
    public sealed class ConfidenceToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var app = Application.Current;
            switch (value is ConfidenceLevel level ? level : ConfidenceLevel.Unknown)
            {
                case ConfidenceLevel.High: return app.TryFindResource("SuccessBrush") as Brush;
                case ConfidenceLevel.Medium: return app.TryFindResource("InfoBrush") as Brush;
                case ConfidenceLevel.Low: return app.TryFindResource("WarnBrush") as Brush;
                default: return app.TryFindResource("Text3Brush") as Brush;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class ConfidenceToTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ConfidenceLevel level)
            {
                return level.ToString();
            }
            return "Unknown";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class ProviderStatusToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var app = Application.Current;
            if (!(value is Compatibility.ProviderStatus status))
            {
                return app.TryFindResource("Text3Brush") as Brush;
            }
            switch (status)
            {
                case Compatibility.ProviderStatus.Available: return app.TryFindResource("SuccessBrush") as Brush;
                case Compatibility.ProviderStatus.NotInstalled: return app.TryFindResource("WarnBrush") as Brush;
                case Compatibility.ProviderStatus.UnsupportedHardware: return app.TryFindResource("InfoBrush") as Brush;
                default: return app.TryFindResource("Text3Brush") as Brush;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class UtcToLocalTimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                // A boxed DateTime? arrives here as a plain DateTime (or null).
                if (value is DateTime utc)
                {
                    return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                }
            }
            catch
            {
            }
            return "Unknown";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Icon path -> ImageSource, safely; empty/missing path yields null.</summary>
    public sealed class GameIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.DecodePixelWidth = 48;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Compares the bound enum/string to ConverterParameter for equality -> bool.</summary>
    public sealed class EnumEqualConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => Equals(value?.ToString(), parameter?.ToString());

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => !(value is bool b && b);

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => !(value is bool b && b);
    }

    /// <summary>double? 0-100 -> proportional star GridLength for metric bar fills.</summary>
    public sealed class PercentToGridLengthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double percent = 0;
            if (value is double d && !double.IsNaN(d) && !double.IsInfinity(d))
            {
                percent = Math.Max(0, Math.Min(100, d));
            }
            return new GridLength(percent, GridUnitType.Star);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    public sealed class LogLevelToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var app = Application.Current;
            if (!(value is Logging.LogLevel level))
            {
                return app.TryFindResource("Text2Brush") as Brush;
            }
            switch (level)
            {
                case Logging.LogLevel.Error:
                case Logging.LogLevel.Fatal: return app.TryFindResource("DangerBrush") as Brush;
                case Logging.LogLevel.Warn: return app.TryFindResource("WarnBrush") as Brush;
                case Logging.LogLevel.Debug: return app.TryFindResource("Text3Brush") as Brush;
                case Logging.LogLevel.Trace: return app.TryFindResource("Text3Brush") as Brush;
                default: return app.TryFindResource("InfoBrush") as Brush;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Old Wolf runtime report -> status chip tone (honest colors).</summary>
    public sealed class RuntimeStatusToToneConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var report = value as OldWolfRuntimeReport;
            if (report == null)
            {
                return ManjarXBridge.App.Models.StatusTone.Neutral;
            }
            switch (report.Status)
            {
                case OldWolfStatus.Installed:
                case OldWolfStatus.UpdateAvailable:
                    return report.DotNet8DesktopRuntimePresent == false
                        ? ManjarXBridge.App.Models.StatusTone.Warning
                        : ManjarXBridge.App.Models.StatusTone.Success;
                case OldWolfStatus.InstalledVersionUnknown:
                    return ManjarXBridge.App.Models.StatusTone.Warning;
                case OldWolfStatus.NotInstalled:
                    return ManjarXBridge.App.Models.StatusTone.Danger;
                default:
                    return ManjarXBridge.App.Models.StatusTone.Neutral;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>GTA VI install report -> status chip tone.</summary>
    public sealed class GameStatusToToneConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var report = value as GtaGameReport;
            if (report == null)
            {
                return ManjarXBridge.App.Models.StatusTone.Neutral;
            }
            if (string.IsNullOrWhiteSpace(report.GameFolder))
            {
                return ManjarXBridge.App.Models.StatusTone.Neutral;
            }
            return report.ExecutableFound
                ? ManjarXBridge.App.Models.StatusTone.Success
                : ManjarXBridge.App.Models.StatusTone.Danger;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Polaris recognition -> status chip tone.</summary>
    public sealed class PolarisStatusToToneConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var info = value as PolarisInfo;
            if (info == null)
            {
                return ManjarXBridge.App.Models.StatusTone.Neutral;
            }
            return info.IsPolaris
                ? ManjarXBridge.App.Models.StatusTone.Success
                : ManjarXBridge.App.Models.StatusTone.Warning;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>bool -> 1.0/0.45 opacity for disabled option rows.</summary>
    public sealed class BoolToOpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b && b ? 1.0 : 0.45;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }

    /// <summary>Accent preset name -> representative swatch brush.</summary>
    public sealed class AccentNameToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var app = Application.Current;
            var name = value as string;
            var key = "Accent." + name;
            var found = app != null ? app.TryFindResource(key) as Brush : null;
            if (found != null)
            {
                return found;
            }
            switch (name)
            {
                case "UltraViolet": return new SolidColorBrush(Color.FromRgb(0x7C, 0x3A, 0xED));
                case "MagentaStorm": return new SolidColorBrush(Color.FromRgb(0xD9, 0x46, 0xEF));
                case "IrisBlue": return new SolidColorBrush(Color.FromRgb(0x81, 0x8C, 0xF8));
                default: return new SolidColorBrush(Color.FromRgb(0xA8, 0x55, 0xF7));
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => null;
    }
}
