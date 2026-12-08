using System.Text.RegularExpressions;

namespace ManjarXBridge.Logging
{
    /// <summary>
    /// Defensive redaction: the log must never contain credentials, tokens or passwords,
    /// even if a caller accidentally passes them in.
    /// </summary>
    public static class LogSanitizer
    {
        private static readonly Regex[] Patterns =
        {
            new Regex(@"github_pat_[A-Za-z0-9_]{10,}", RegexOptions.Compiled),
            new Regex(@"gh[pousr]_[A-Za-z0-9]{10,}", RegexOptions.Compiled),
            new Regex(@"sk-[A-Za-z0-9_\-]{10,}", RegexOptions.Compiled),
            new Regex(@"Bearer\s+[A-Za-z0-9\._\-]{10,}", RegexOptions.Compiled | RegexOptions.IgnoreCase),
            new Regex(@"(?i)(api[_\-]?key|token|password|passwd|pwd|secret)\s*[=:]\s*[^\s;&'""']+", RegexOptions.Compiled)
        };

        private const string Redacted = "[REDACTED]";

        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? string.Empty;
            }
            var result = text;
            foreach (var pattern in Patterns)
            {
                result = pattern.Replace(result, Redacted);
            }
            if (result.Length > 6000)
            {
                result = result.Substring(0, 6000) + "…(truncated)";
            }
            return result;
        }
    }
}
