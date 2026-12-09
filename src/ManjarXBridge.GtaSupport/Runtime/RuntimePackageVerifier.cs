using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using ManjarXBridge.Logging;

namespace ManjarXBridge.GtaSupport.Runtime
{
    /// <summary>Normalised GitHub release metadata used by the runtime installer.</summary>
    public sealed class OldWolfReleaseInfo
    {
        public string Tag { get; set; }
        public string Name { get; set; }
        public bool IsPrerelease { get; set; }
        public string HtmlUrl { get; set; }
        /// <summary>Asset file name (e.g. OldWolf-rx580-simo.zip).</summary>
        public string AssetName { get; set; }
        /// <summary>Browser download URL of the asset.</summary>
        public string AssetUrl { get; set; }
        /// <summary>Asset size in bytes when known.</summary>
        public long? AssetSize { get; set; }
        /// <summary>Declared SHA-256 (lowercase hex, no prefix) when upstream published one.</summary>
        public string Sha256 { get; set; }
        /// <summary>Where the digest was read from (asset digest field / release notes body / none).</summary>
        public string Sha256Source { get; set; }
    }

    /// <summary>
    /// Reads release metadata from the official upstream GitHub repository. Read-only HTTP:
    /// MANJAR never publishes, forks or modifies the upstream project.
    /// </summary>
    public sealed class GitHubReleaseClient
    {
        public const string UpstreamOwner = "bymsec";
        public const string UpstreamRepo = "victory-rx580";
        public const string UpstreamUrl = "https://github.com/" + UpstreamOwner + "/" + UpstreamRepo;
        public const string OfficialAssetName = "OldWolf-rx580-simo.zip";

        private readonly ILogger _logger;

        public GitHubReleaseClient(ILogger logger)
        {
            _logger = logger;
        }

        public IReadOnlyList<OldWolfReleaseInfo> GetReleases()
        {
            var json = DownloadText(
                "https://api.github.com/repos/" + UpstreamOwner + "/" + UpstreamRepo + "/releases?per_page=30");
            return ParseReleasesJson(json);
        }

        public OldWolfReleaseInfo GetLatestRelease()
        {
            var json = DownloadText(
                "https://api.github.com/repos/" + UpstreamOwner + "/" + UpstreamRepo + "/releases/latest");
            var list = ParseReleasesJson("[" + json + "]");
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>Parses the GitHub releases JSON. Public for unit tests.</summary>
        public static IReadOnlyList<OldWolfReleaseInfo> ParseReleasesJson(string json)
        {
            var result = new List<OldWolfReleaseInfo>();
            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }
            var token = Newtonsoft.Json.Linq.JToken.Parse(json);
            var array = token as Newtonsoft.Json.Linq.JArray ?? new Newtonsoft.Json.Linq.JArray(token);
            foreach (var release in array)
            {
                var info = new OldWolfReleaseInfo
                {
                    Tag = (string)release["tag_name"],
                    Name = (string)release["name"] ?? (string)release["tag_name"],
                    IsPrerelease = (bool?)release["prerelease"] == true,
                    HtmlUrl = (string)release["html_url"],
                    Sha256Source = null
                };

                // Preferred: GitHub asset digest field (sha256:<hex>) when present.
                var assets = release["assets"] as Newtonsoft.Json.Linq.JArray;
                if (assets != null)
                {
                    foreach (var asset in assets)
                    {
                        var assetName = (string)asset["name"];
                        if (string.Equals(assetName, OfficialAssetName, StringComparison.OrdinalIgnoreCase))
                        {
                            info.AssetName = assetName;
                            info.AssetUrl = (string)asset["browser_download_url"];
                            info.AssetSize = (long?)asset["size"];
                            var digest = (string)asset["digest"];
                            if (!string.IsNullOrWhiteSpace(digest) &&
                                digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                            {
                                info.Sha256 = digest.Substring(7).ToLowerInvariant();
                                info.Sha256Source = "GitHub asset digest";
                            }
                            break;
                        }
                    }
                }

                // Fallback: the release body prints "sha256:<hex>" next to the asset name.
                if (info.Sha256 == null)
                {
                    var bodyDigest = ExtractBodyDigest((string)release["body"]);
                    if (bodyDigest != null)
                    {
                        info.Sha256 = bodyDigest;
                        info.Sha256Source = "Release notes body";
                    }
                }
                result.Add(info);
            }
            return result;
        }

        /// <summary>Extracts a "sha256:<hex>" digest from release-note text. Public for unit tests.</summary>
        public static string ExtractBodyDigest(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }
            var index = body.IndexOf("sha256:", StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                var start = index + 7;
                var hex = new System.Text.StringBuilder();
                for (int i = start; i < body.Length && hex.Length < 64; i++)
                {
                    var c = body[i];
                    if (Uri.IsHexDigit(c))
                    {
                        hex.Append(c);
                    }
                    else
                    {
                        break;
                    }
                }
                if (hex.Length == 64)
                {
                    return hex.ToString().ToLowerInvariant();
                }
                index = body.IndexOf("sha256:", index + 7, StringComparison.OrdinalIgnoreCase);
            }
            return null;
        }

        private string DownloadText(string url)
        {
            _logger?.Info("runtime", "Fetching " + url);
            using (var client = new System.Net.WebClient())
            {
                client.Headers.Add("User-Agent", "ManjarXBridge-RuntimeCheck");
                client.Headers.Add("Accept", "application/vnd.github+json");
                return client.DownloadString(url);
            }
        }
    }

    /// <summary>
    /// Verifies and extracts the official Old Wolf archive. All logic is pure and unit tested:
    /// - SHA-256 must match the digest published by upstream, otherwise installation aborts.
    /// - Archive entries are validated against path traversal and absolute paths before extraction.
    /// - Upstream license and notice files are preserved into a "licenses" folder.
    /// </summary>
    public static class RuntimePackageVerifier
    {
        public static string ComputeSha256(string filePath)
        {
            using (var stream = File.OpenRead(filePath))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                return ToHex(hash);
            }
        }

        public static string ToHex(byte[] bytes)
        {
            var sb = new System.Text.StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>True when the file at path matches the expected lowercase hex digest.</summary>
        public static bool VerifySha256(string filePath, string expectedSha256)
        {
            if (string.IsNullOrWhiteSpace(expectedSha256))
            {
                return false;
            }
            var expected = expectedSha256.Trim().ToLowerInvariant();
            if (expected.Length != 64 || !IsHex(expected))
            {
                return false;
            }
            var actual = ComputeSha256(filePath);
            return string.Equals(actual, expected, StringComparison.Ordinal);
        }

        private static bool IsHex(string text)
        {
            foreach (var c in text)
            {
                if (!Uri.IsHexDigit(c))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Extracts a zip archive safely into targetDir. Rejects entries that escape the
        /// target directory, absolute paths, or entries larger than maxEntryBytes.
        /// Returns the list of extracted relative paths.
        /// </summary>
        public static IReadOnlyList<string> SafeExtract(string archivePath, string targetDir,
            long maxEntryBytes = 1_500_000_000)
        {
            var extracted = new List<string>();
            Directory.CreateDirectory(targetDir);
            var targetRoot = Path.GetFullPath(targetDir);

            using (var archive = ZipFile.OpenRead(archivePath))
            {
                foreach (var entry in archive.Entries)
                {
                    var relative = SanitizeEntryName(entry.FullName);
                    if (relative == null)
                    {
                        continue;
                    }
                    if (entry.Length > maxEntryBytes)
                    {
                        throw new IOException(
                            "Archive entry '" + entry.FullName + "' exceeds the allowed size limit (" +
                            entry.Length + " > " + maxEntryBytes + " bytes).");
                    }
                    var targetPath = Path.GetFullPath(Path.Combine(targetRoot, relative));
                    if (!targetPath.StartsWith(targetRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(targetPath, targetRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException(
                            "Archive entry '" + entry.FullName + "' would extract outside the target directory. Installation aborted.");
                    }
                    if (string.IsNullOrEmpty(Path.GetFileName(targetPath)))
                    {
                        Directory.CreateDirectory(targetPath);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                    using (var entryStream = entry.Open())
                    using (var fileStream = File.Create(targetPath))
                    {
                        CopyWithLimit(entryStream, fileStream, maxEntryBytes);
                    }
                    extracted.Add(relative);
                }
            }
            return extracted;
        }

        private static void CopyWithLimit(Stream source, Stream target, long maxBytes)
        {
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    throw new IOException("Archive entry exceeded the size limit during extraction.");
                }
                target.Write(buffer, 0, read);
            }
        }

        /// <summary>
        /// Normalizes an archive entry name to a safe relative path, or null when the entry
        /// must be rejected (path traversal, drive letters, UNC paths, or absolute paths).
        /// </summary>
        public static string SanitizeEntryName(string entryName)
        {
            if (string.IsNullOrWhiteSpace(entryName))
            {
                return null;
            }
            var normalized = entryName.Replace('\\', '/');
            if (normalized.Contains("..") ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                normalized.IndexOf(":", StringComparison.Ordinal) >= 0 ||
                normalized.StartsWith("//", StringComparison.Ordinal))
            {
                return null;
            }
            var parts = normalized.Split('/');
            var clean = new List<string>();
            foreach (var part in parts)
            {
                if (part.Length == 0 || part == ".")
                {
                    continue;
                }
                if (part == "..")
                {
                    return null;
                }
                clean.Add(part);
            }
            if (clean.Count == 0)
            {
                return null;
            }
            return string.Join(Path.DirectorySeparatorChar.ToString(), clean);
        }

        /// <summary>
        /// Copies LICENSE / NOTICE / COPYING style files out of the extracted runtime into
        /// "licenses" so the upstream GPL notices always ship with the installed runtime.
        /// </summary>
        public static IReadOnlyList<string> PreserveLicenseFiles(string runtimeDir, ILogger logger)
        {
            var copied = new List<string>();
            try
            {
                var licensesDir = Path.Combine(runtimeDir, "licenses");
                Directory.CreateDirectory(licensesDir);
                foreach (var file in Directory.GetFiles(runtimeDir, "*", SearchOption.TopDirectoryOnly))
                {
                    var name = Path.GetFileName(file);
                    var upper = name.ToUpperInvariant();
                    if (upper.StartsWith("LICENSE") || upper.StartsWith("COPYING") || upper.StartsWith("NOTICE") ||
                        upper.StartsWith("README") || upper.StartsWith("THIRD"))
                    {
                        var target = Path.Combine(licensesDir, name);
                        File.Copy(file, target, true);
                        copied.Add(name);
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.Warn("runtime", "License preservation failed (continuing).", ex);
            }
            return copied;
        }
    }
}
