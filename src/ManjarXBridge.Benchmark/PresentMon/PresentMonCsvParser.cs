using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ManjarXBridge.Benchmark.PresentMon
{
    /// <summary>One parsed frame row from a PresentMon CSV.</summary>
    public sealed class PresentFrame
    {
        public double? MsBetweenAppPresent { get; set; }
        public double? MsBetweenPresents { get; set; }
        public double? MsBetweenDisplayChange { get; set; }
        /// <summary>"Application", "Generated"/"Driver"/"SDK" style value of the FrameType column, when present.</summary>
        public string FrameType { get; set; }
        /// <summary>True when this frame was actually displayed on screen (when the CSV exposes it).</summary>
        public bool? WasDisplayed { get; set; }
        /// <summary>True when the row was produced by a frame-generation SDK/driver, when known.</summary>
        public bool IsGeneratedFrame { get; set; }
    }

    /// <summary>Result of parsing a PresentMon CSV capture.</summary>
    public sealed class PresentMonParseResult
    {
        public List<PresentFrame> Frames { get; } = new List<PresentFrame>();
        /// <summary>Columns that were actually mapped, for the report ("Measured with ...").</summary>
        public List<string> MappedColumns { get; } = new List<string>();
        public string DetectedFormat { get; set; }
        public int SkippedRows { get; set; }
    }

    /// <summary>
    /// Tolerant parser for PresentMon CSV output (MIT tool by Intel, official releases).
    /// Columns are mapped BY HEADER NAME, so both 1.x and 2.x layouts work without
    /// hardcoding a file version. Values that cannot be measured stay null - the
    /// benchmark distinguishes REAL rendered frames (application presents) from
    /// GENERATED frames (frame generation SDK) using the FrameType column when the
    /// capture exposes it; it never merges the two.
    /// </summary>
    public static class PresentMonCsvParser
    {
        public static PresentMonParseResult ParseFile(string csvPath)
        {
            return Parse(File.ReadAllLines(csvPath));
        }

        public static PresentMonParseResult Parse(IReadOnlyList<string> lines)
        {
            var result = new PresentMonParseResult();
            if (lines == null || lines.Count < 2)
            {
                result.DetectedFormat = "empty";
                return result;
            }

            var header = SplitCsvLine(lines[0]);
            int iAppPresent = FindColumn(header, "MsBetweenAppPresent", "MsBetweenAppStart", "MsInPresentAPI");
            int iPresents = FindColumn(header, "MsBetweenPresents");
            int iDisplayChange = FindColumn(header, "MsBetweenDisplayChange", "MsBetweenDisplayConfirm");
            int iFrameType = FindColumn(header, "FrameType", "PresentRuntime");
            int iDisplayedTime = FindColumn(header, "DisplayedTime", "MsDisplayedTime");
            int iDisplayedFlag = FindColumn(header, "Displayed", "FinalState");

            if (iAppPresent >= 0)
            {
                result.MappedColumns.Add(header[iAppPresent]);
            }
            if (iPresents >= 0)
            {
                result.MappedColumns.Add(header[iPresents]);
            }
            if (iDisplayChange >= 0)
            {
                result.MappedColumns.Add(header[iDisplayChange]);
            }
            if (iFrameType >= 0)
            {
                result.MappedColumns.Add(header[iFrameType]);
            }
            result.DetectedFormat = result.MappedColumns.Count > 0 ? "mapped " + result.MappedColumns.Count + " column(s)" : "unknown columns";

            for (int line = 1; line < lines.Count; line++)
            {
                var raw = lines[line];
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }
                var cells = SplitCsvLine(raw);
                var frame = new PresentFrame();

                if (iAppPresent >= 0 && iAppPresent < cells.Length)
                {
                    frame.MsBetweenAppPresent = ParseDouble(cells[iAppPresent]);
                }
                if (frame.MsBetweenAppPresent == null && iPresents >= 0 && iPresents < cells.Length)
                {
                    frame.MsBetweenPresents = ParseDouble(cells[iPresents]);
                }
                else if (iPresents >= 0 && iPresents < cells.Length)
                {
                    frame.MsBetweenPresents = ParseDouble(cells[iPresents]);
                }
                if (iDisplayChange >= 0 && iDisplayChange < cells.Length)
                {
                    frame.MsBetweenDisplayChange = ParseDouble(cells[iDisplayChange]);
                }
                if (iFrameType >= 0 && iFrameType < cells.Length)
                {
                    frame.FrameType = NullIfEmpty(cells[iFrameType]);
                    frame.IsGeneratedFrame = frame.FrameType != null &&
                        (frame.FrameType.IndexOf("generated", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         frame.FrameType.IndexOf("driver", StringComparison.OrdinalIgnoreCase) >= 0);
                }
                if (iDisplayedTime >= 0 && iDisplayedTime < cells.Length)
                {
                    frame.WasDisplayed = IsNumeric(NullIfEmpty(cells[iDisplayedTime]));
                }
                else if (iDisplayedFlag >= 0 && iDisplayedFlag < cells.Length)
                {
                    var value = cells[iDisplayedFlag];
                    // "Displayed" boolean columns or PresentMon state-name columns.
                    frame.WasDisplayed =
                        value.IndexOf("displayed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        string.Equals(value.Trim(), "1", StringComparison.Ordinal) ||
                        string.Equals(value.Trim(), "True", StringComparison.OrdinalIgnoreCase);
                }

                if (frame.MsBetweenAppPresent == null && frame.MsBetweenPresents == null)
                {
                    result.SkippedRows++;
                    continue;
                }
                result.Frames.Add(frame);
            }
            return result;
        }

        private static string NullIfEmpty(string text)
        {
            return string.IsNullOrWhiteSpace(text) || text == "NA" || text == "N/A" ? null : text.Trim();
        }

        private static double? ParseDouble(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text == "NA" || text == "N/A")
            {
                return null;
            }
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }
            return null;
        }

        private static bool IsNumeric(string text)
        {
            return text != null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        }

        private static int FindColumn(string[] header, params string[] names)
        {
            foreach (var name in names)
            {
                for (int i = 0; i < header.Length; i++)
                {
                    if (string.Equals(header[i].Trim(), name, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

        /// <summary>Minimal CSV splitter that honours quoted fields. Public for unit tests.</summary>
        public static string[] SplitCsvLine(string line)
        {
            var cells = new List<string>();
            var current = new System.Text.StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    cells.Add(current.ToString());
                    current.Length = 0;
                }
                else
                {
                    current.Append(c);
                }
            }
            cells.Add(current.ToString());
            return cells.ToArray();
        }
    }
}
