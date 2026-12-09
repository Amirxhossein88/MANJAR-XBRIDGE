using System;
using System.Collections.Generic;
using System.Linq;

namespace ManjarXBridge.GtaSupport.Gpu
{
    /// <summary>Recognition verdict for a detected GPU.</summary>
    public sealed class PolarisInfo
    {
        public bool IsPolaris { get; set; }
        /// <summary>e.g. "Ellesmere (GCN 4 - Polaris)" or "Polaris 12".</summary>
        public string Architecture { get; set; }
        /// <summary>Recognized marketing family, e.g. "AMD Radeon RX 580".</summary>
        public string Family { get; set; }
        /// <summary>Polyhymnia-style match reason ("PCI device id", "name pattern").</summary>
        public string MatchReason { get; set; }
        /// <summary>
        /// Native mesh shader support from a documented static capability table for GCN4.
        /// Polaris has NO hardware mesh shaders - the upstream runtime exists precisely to
        /// emulate them. Never reported as true for Polaris. Null when unknown (not Polaris).
        /// </summary>
        public bool? NativeMeshShaderSupport { get; set; }
        /// <summary>Source label for the capability verdict.</summary>
        public string CapabilitySource { get; set; }
        /// <summary>PCI device id parsed from the PNP id ("67DF"), when present.</summary>
        public string PciDeviceId { get; set; }
    }

    /// <summary>
    /// Recognizes AMD Polaris-class GPUs (RX 580 8GB is the primary target; RX 590, RX 590
    /// GME, RX 570/560 and other Polaris parts are also recognized) from WMI name and
    /// PNPDeviceID strings. Pure string logic, fully unit tested.
    /// </summary>
    public static class PolarisCatalog
    {
        // PCI vendor 0x1002 = AMD. Device ids observed across the Polaris family
        // (documented static table; the runtime's own NOTES confirm RX 580 targeting).
        private static readonly string[] EllesmereDeviceIds =
        {
            "67DF", // RX 470/480/570/580/590 (most board SKUs, incl. RX 590 GME variants)
            "67E0", "67E1", "67E3", "67E7", "67E8", "67E9", "67EB", "67EF", "67FF"
        };

        private static readonly string[] Polaris11DeviceIds = { "67E3", "67E7", "67E9", "67EB" };
        private static readonly string[] Polaris12DeviceIds = { "698F", "699F", "6995", "6985", "6997" };
        private static readonly string[] Polaris10DeviceIds = { "67C0", "67C2", "67C4", "67C7", "67CA", "67CC", "67CF", "67D0" };

        public static PolarisInfo Identify(string adapterName, string pnpDeviceId)
        {
            var info = new PolarisInfo
            {
                CapabilitySource = "Static capability table for GCN 4 (Polaris): no hardware mesh shaders; the external runtime emulates them in software."
            };

            var deviceId = ExtractDeviceId(pnpDeviceId);
            info.PciDeviceId = deviceId;

            // 1) PCI device id match (strongest signal).
            if (deviceId != null)
            {
                if (EllesmereDeviceIds.Contains(deviceId))
                {
                    info.IsPolaris = true;
                    info.NativeMeshShaderSupport = false;
                    info.Architecture = "Ellesmere (GCN 4 - Polaris)";
                    info.MatchReason = "PCI device id 0x" + deviceId;
                    info.Family = FamilyFromName(adapterName) ?? "AMD Radeon RX 500/400 series (Ellesmere)";
                    return info;
                }
                if (Polaris12DeviceIds.Contains(deviceId))
                {
                    info.IsPolaris = true;
                    info.NativeMeshShaderSupport = false;
                    info.Architecture = "Polaris 12 (GCN 4)";
                    info.MatchReason = "PCI device id 0x" + deviceId;
                    info.Family = FamilyFromName(adapterName) ?? "AMD Radeon RX 500 series (Polaris 12)";
                    return info;
                }
                if (Polaris10DeviceIds.Contains(deviceId))
                {
                    info.IsPolaris = true;
                    info.NativeMeshShaderSupport = false;
                    info.Architecture = "Polaris 10 (GCN 4)";
                    info.MatchReason = "PCI device id 0x" + deviceId;
                    info.Family = FamilyFromName(adapterName) ?? "AMD Radeon RX 470/560D class (Polaris 10)";
                    return info;
                }
            }

            // 2) Marketing-name match (needed when the PNP id is unavailable).
            var family = FamilyFromName(adapterName);
            if (family != null)
            {
                info.IsPolaris = true;
                info.NativeMeshShaderSupport = false;
                info.Architecture = "GCN 4 (Polaris)";
                info.MatchReason = "Adapter name pattern";
                info.Family = family;
                return info;
            }

            info.IsPolaris = false;
            info.Architecture = null;
            info.MatchReason = deviceId != null ? "PCI device id 0x" + deviceId + " is not a Polaris part" : "No Polaris signature found";
            info.Family = null;
            info.NativeMeshShaderSupport = null;
            info.CapabilitySource = null;
            return info;
        }

        /// <summary>Extracts the DEV_ hex id from a PNPDeviceID such as PCI\VEN_1002 and DEV_67DF (subsystem suffixes ignored).</summary>
        public static string ExtractDeviceId(string pnpDeviceId)
        {
            if (string.IsNullOrWhiteSpace(pnpDeviceId))
            {
                return null;
            }
            var upper = pnpDeviceId.ToUpperInvariant();
            var index = upper.IndexOf("DEV_", StringComparison.Ordinal);
            if (index < 0 || index + 8 > upper.Length)
            {
                return null;
            }
            var candidate = upper.Substring(index + 4, 4);
            foreach (var c in candidate)
            {
                if (!Uri.IsHexDigit(c))
                {
                    return null;
                }
            }
            return candidate;
        }

        private static string FamilyFromName(string adapterName)
        {
            if (string.IsNullOrWhiteSpace(adapterName))
            {
                return null;
            }
            var name = adapterName.ToUpperInvariant();
            if (!name.Contains("RADEON") && !name.Contains("AMD") && !name.Contains("ATI"))
            {
                return null;
            }
            if (name.Contains("RX 590 GME")) return "AMD Radeon RX 590 GME";
            if (name.Contains("RX 590")) return "AMD Radeon RX 590";
            if (name.Contains("RX 580")) return "AMD Radeon RX 580";
            if (name.Contains("RX 570")) return "AMD Radeon RX 570";
            if (name.Contains("RX 560")) return "AMD Radeon RX 560";
            if (name.Contains("RX 550")) return "AMD Radeon RX 550";
            if (name.Contains("RX 540")) return "AMD Radeon RX 540";
            if (name.Contains("RX 480")) return "AMD Radeon RX 480";
            if (name.Contains("RX 470")) return "AMD Radeon RX 470";
            return null;
        }
    }

    /// <summary>GPU temperature probe contract. AMD ADLX is not queried in v0.2; honesty first.</summary>
    public static class GpuTemperatureProbe
    {
        /// <summary>
        /// v0.2.0: GPU temperature is reported as unavailable on AMD Polaris because there is
        /// no safe generic source (ADLX/ADL SDKs are not queried). NVIDIA cards may expose
        /// nvidia-smi, but the RX 580 target does not need it. Never a fabricated value.
        /// </summary>
        public static double? TryGetTemperatureCelsius(string adapterName)
        {
            return null;
        }
    }
}
