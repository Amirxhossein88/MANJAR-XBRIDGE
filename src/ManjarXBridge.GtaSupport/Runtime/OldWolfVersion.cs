using System;
using System.Linq;

namespace ManjarXBridge.GtaSupport.Runtime
{
    /// <summary>
    /// Version handling for Old Wolf releases. Upstream uses tags like "v0.3.4" and also
    /// four-part hotfix versions like "v0.3.3.1" (see the v0.3.3.1 hotfix), so comparisons
    /// must be numeric with up to four components - never string compares.
    /// </summary>
    public static class OldWolfVersion
    {
        /// <summary>Parses "v0.3.4", "0.3.4", "0.3.3.1" or a folder/file version string. Returns null when unparseable.</summary>
        public static Version TryParse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            var cleaned = text.Trim().TrimStart('v', 'V').Trim();
            // Find the first run of digits/dots anywhere in the string (handles
            // prefixes like "OldWolf 0.2.9").
            int start = 0;
            while (start < cleaned.Length && !char.IsDigit(cleaned[start]))
            {
                start++;
            }
            if (start >= cleaned.Length)
            {
                return null;
            }
            int end = start;
            while (end < cleaned.Length &&
                   (char.IsDigit(cleaned[end]) || cleaned[end] == '.'))
            {
                end++;
            }
            var core = cleaned.Substring(start, end - start).TrimEnd('.');
            if (core.Length == 0 || core.All(c => c == '.'))
            {
                return null;
            }
            try
            {
                var version = new Version(core);
                if (version.Major < 0 || version.Minor < 0)
                {
                    return null;
                }
                return version;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        /// <summary>True when left is strictly newer than right.</summary>
        public static bool IsNewerThan(string left, string right)
        {
            var l = TryParse(left);
            var r = TryParse(right);
            if (l == null || r == null)
            {
                return false;
            }
            return l > r;
        }

        /// <summary>True when the installed version is at least the required one.</summary>
        public static bool IsAtLeast(string version, string required)
        {
            var v = TryParse(version);
            var r = TryParse(required);
            if (v == null || r == null)
            {
                return false;
            }
            return v >= r;
        }
    }

    /// <summary>
    /// Verified capability gates for the Old Wolf runtime, derived only from published
    /// upstream release notes (bymsec/victory-rx580). Never widened without an upstream
    /// source.
    /// </summary>
    public static class OldWolfCapabilities
    {
        /// <summary>Frame generation (Off / 2x / 3x) was introduced in Old Wolf v0.3.1.</summary>
        public const string FrameGenerationSince = "0.3.1";

        /// <summary>The upstream README documents the FSR Quality upscaler for the rx580 runtime line.</summary>
        public const string FsrSince = "0.3.0";

        public static bool SupportsFrameGeneration(string runtimeVersion) =>
            OldWolfVersion.IsAtLeast(runtimeVersion, FrameGenerationSince);

        public static bool SupportsFsr(string runtimeVersion) =>
            OldWolfVersion.IsAtLeast(runtimeVersion, FsrSince);
    }
}
