using System;

namespace ManjarXBridge.Core.Helpers
{
    public static class ByteFormatter
    {
        public static string FormatBytes(long? bytes)
        {
            if (!bytes.HasValue)
            {
                return "Unknown";
            }
            return FormatBytes(bytes.Value);
        }

        public static string FormatBytes(long bytes)
        {
            double value = bytes;
            string[] units = { "B", "KB", "MB", "GB", "TB", "PB" };
            int unit = 0;
            while (value >= 1024.0 && unit < units.Length - 1)
            {
                value /= 1024.0;
                unit++;
            }
            return unit == 0
                ? $"{(long)value} {units[unit]}"
                : $"{value.ToString("0.##")} {units[unit]}";
        }

        public static string FormatGigabytes(long? bytes)
        {
            if (!bytes.HasValue)
            {
                return "Unknown";
            }
            return $"{Math.Round(bytes.Value / (1024.0 * 1024.0 * 1024.0), 1):0.#} GB";
        }
    }
}
