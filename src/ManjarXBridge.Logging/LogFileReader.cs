using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ManjarXBridge.Logging
{
    /// <summary>Reads back the persisted log file for the Logs page "Refresh" action.</summary>
    public static class LogFileReader
    {
        public static IReadOnlyList<string> ReadLastLines(string path, int maxLines)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return new List<string>();
                }
                var allLines = File.ReadAllLines(path);
                if (allLines.Length <= maxLines)
                {
                    return allLines;
                }
                return allLines.Skip(allLines.Length - maxLines).ToList();
            }
            catch
            {
                return new List<string>();
            }
        }
    }
}
