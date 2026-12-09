using System;
using System.Collections.Generic;

namespace ManjarXBridge.GtaSupport.Runtime
{
    /// <summary>External runtime families known to MANJAR XBRIDGE.</summary>
    public enum RuntimeKind
    {
        None,
        /// <summary>VIctory-RX580 / Old Wolf launcher (GPL-3.0-or-later). Emulates mesh shaders on Polaris.</summary>
        OldWolf,
        /// <summary>LarpCity (GPL-3.0-or-later). Requires hardware DirectX 12 mesh shaders.</summary>
        Larp
    }

    /// <summary>Honest GPU generation classification used for capability gating.</summary>
    public enum GpuGeneration
    {
        Unknown,
        /// <summary>AMD GCN 4/5: RX 400/500 (Polaris) - no hardware mesh shaders.</summary>
        AmdPolaris,
        /// <summary>AMD Vega and RDNA 1 (RX 5000) - no hardware mesh shaders.</summary>
        AmdVegaOrRdna1,
        /// <summary>AMD RDNA 2 and newer (RX 6000/7000/9000) - hardware mesh shaders.</summary>
        AmdRdna2Plus,
        /// <summary>NVIDIA Turing and newer (GTX 16xx, RTX 20xx+) - hardware mesh shaders.</summary>
        NvidiaTuringPlus,
        /// <summary>NVIDIA Maxwell/Pascal (GTX 9xx/10xx) - no hardware mesh shaders.</summary>
        NvidiaPreTuring,
        /// <summary>Intel Arc or other vendors - capabilities unknown to this matrix.</summary>
        OtherVendor
    }

    /// <summary>Verdict for a runtime + GPU combination.</summary>
    public enum RuntimeVerdict
    {
        /// <summary>Officially compatible; launch allowed.</summary>
        Supported,
        /// <summary>Works but upstream labels it experimental or untested on this GPU; launch allowed with a warning.</summary>
        Experimental,
        /// <summary>Documented incompatibility; launch is blocked and the reason is shown instead of a black screen.</summary>
        Blocked,
        /// <summary>Capabilities could not be determined; honest "unknown" state.</summary>
        Unknown
    }

    /// <summary>Result of evaluating one runtime against the detected hardware.</summary>
    public sealed class RuntimeCapabilityResult
    {
        public RuntimeVerdict Verdict { get; set; }
        public bool IsLaunchAllowed { get; set; }
        public string Title { get; set; }
        public string Summary { get; set; }
        public List<string> Reasons { get; } = new List<string>();
        public List<string> Requirements { get; } = new List<string>();
        /// <summary>Where this verdict comes from (upstream release notes, issues, README).</summary>
        public string SourceNote { get; set; }
    }

    /// <summary>
    /// Genuine runtime capability selection. Every rule below is taken from the
    /// upstream projects' own published words - never invented by MANJAR. Full
    /// citations live in docs/LARP-COMPATIBILITY-RESEARCH.md.
    ///
    /// Key documented facts (checked 2026-12-09):
    /// - LarpCity v1.2.3-amd.1 release notes: "RX 5000 and older cards (RDNA 1, Vega,
    ///   Polaris) still can't run the game: they have no mesh shaders, which the game
    ///   needs ( #417 )."
    /// - LarpCity issue #417 (compute-shader mesh shader emulation fallback) is still
    ///   OPEN with no merged implementation as of v1.3.0 (2026-12-09).
    /// - VIctory-RX580 README: mesh shader emulation for GPUs without them, "tested on
    ///   AMD Radeon RX 580 8 GB only. Other DirectX 12 cards may work, nothing
    ///   promised." Requires Windows 10/11 64-bit, .NET 8 Desktop Runtime, and the
    ///   upstream recommendation is 32 GB RAM (16 GB is documented as not enough).
    /// </summary>
    public static class RuntimeCapabilityMatrix
    {
        /// <summary>Status of the LARP compute-shader fallback, kept as data so tests and UI share one truth.</summary>
        public const string LarpComputeFallbackStatus = "Not implemented (issue #417 open, no merged PR as of LarpCity v1.3.0, 2026-12-09)";

        public const string LarpPolarisQuote =
            "RX 5000 and older cards (RDNA 1, Vega, Polaris) still can't run the game: they have no mesh shaders, which the game needs.";

        public const string OldWolfScopeQuote =
            "Tested on AMD Radeon RX 580 8 GB only. Other DirectX 12 cards may work, nothing promised.";

        /// <summary>Minimum Windows requirement shared by both upstream projects.</summary>
        public const string OsRequirement = "Windows 10 or 11 x64";

        /// <summary>Classifies a GPU adapter into a generation from name + Polaris detection.</summary>
        public static GpuGeneration ClassifyGpu(bool isPolaris, bool? nativeMeshShaderSupport, string adapterName)
        {
            if (isPolaris)
            {
                return GpuGeneration.AmdPolaris;
            }
            if (nativeMeshShaderSupport == true)
            {
                return GpuGeneration.AmdRdna2Plus;
            }

            var name = adapterName == null ? "" : adapterName.ToUpperInvariant();

            if (name.Contains("ARC") || name.StartsWith("INTEL"))
            {
                return GpuGeneration.OtherVendor;
            }
            if (name.Contains("RTX"))
            {
                return GpuGeneration.NvidiaTuringPlus;
            }
            if (name.Contains("GTX 16"))
            {
                return GpuGeneration.NvidiaTuringPlus;
            }
            if (name.Contains("GTX 10") || name.Contains("GTX 9"))
            {
                return GpuGeneration.NvidiaPreTuring;
            }
            if (name.Contains("VEGA"))
            {
                return GpuGeneration.AmdVegaOrRdna1;
            }
            // AMD RDNA generations by marketing series. Checked from newest to oldest
            // so "RX 9070" never matches the "RX 5..." Polaris patterns.
            if (name.Contains("RX 90") || name.Contains("RX 9000"))
            {
                return GpuGeneration.AmdRdna2Plus;
            }
            if (name.Contains("RX 7") || name.Contains("RX 7000"))
            {
                return GpuGeneration.AmdRdna2Plus;
            }
            if (name.Contains("RX 6") || name.Contains("RX 6000"))
            {
                return GpuGeneration.AmdRdna2Plus;
            }
            if (name.Contains("RX 5500") || name.Contains("RX 5600") || name.Contains("RX 5700") || name.Contains("RX 5000"))
            {
                return GpuGeneration.AmdVegaOrRdna1;
            }
            if (name.Contains("RX 5") || name.Contains("RX 4") || name.Contains("R9") || name.Contains("R7"))
            {
                return GpuGeneration.AmdPolaris;
            }

            return GpuGeneration.Unknown;
        }

        /// <summary>True when the architecture family is documented to have hardware mesh shaders.</summary>
        public static bool HasHardwareMeshShaders(GpuGeneration generation)
        {
            return generation == GpuGeneration.AmdRdna2Plus || generation == GpuGeneration.NvidiaTuringPlus;
        }

        /// <summary>
        /// Evaluates a runtime against the detected hardware. Never allows a launch
        /// that upstream documents as impossible; always explains itself.
        /// </summary>
        public static RuntimeCapabilityResult Evaluate(
            RuntimeKind runtime,
            GpuGeneration gpu,
            string runtimeVersion,
            bool isWindows1011X64)
        {
            var result = new RuntimeCapabilityResult();

            if (!isWindows1011X64)
            {
                result.Verdict = RuntimeVerdict.Blocked;
                result.IsLaunchAllowed = false;
                result.Title = "Unsupported operating system";
                result.Summary = "Both upstream runtimes require Windows 10 or 11 x64.";
                result.Reasons.Add("Detected OS is not Windows 10/11 x64.");
                result.SourceNote = "Upstream README requirements (Old Wolf; LarpCity).";
                return result;
            }

            switch (runtime)
            {
                case RuntimeKind.OldWolf:
                    return EvaluateOldWolf(gpu, runtimeVersion, result);
                case RuntimeKind.Larp:
                    return EvaluateLarp(gpu, runtimeVersion, result);
                default:
                    result.Verdict = RuntimeVerdict.Blocked;
                    result.IsLaunchAllowed = false;
                    result.Title = "No runtime selected";
                    result.Summary = "Select and install a runtime to launch GTA VI. MANJAR never bundles or modifies runtimes.";
                    result.SourceNote = "MANJAR runtime policy: external, user-installed, officially downloaded runtimes only.";
                    return result;
            }
        }

        private static RuntimeCapabilityResult EvaluateOldWolf(GpuGeneration gpu, string version, RuntimeCapabilityResult result)
        {
            result.SourceNote = "VIctory-RX580 README and release notes (Old Wolf).";
            result.Requirements.Add(".NET 8 Desktop Runtime (x64)");
            result.Requirements.Add("RAM guidance: 32 GB recommended upstream; 16 GB is an experimental configuration in MANJAR");
            result.Requirements.Add("Sufficient page file and free SSD space");

            if (!string.IsNullOrWhiteSpace(version))
            {
                result.Title = "Old Wolf runtime " + version;
            }
            else
            {
                result.Title = "Old Wolf runtime (version not detected)";
            }

            if (gpu == GpuGeneration.AmdPolaris)
            {
                result.Verdict = RuntimeVerdict.Experimental;
                result.IsLaunchAllowed = true;
                result.Summary = "Mesh shader emulation for GPUs without them, tested upstream on RX 580 8 GB. Expect roughly 10-18 real FPS according to upstream; frame generation (runtime 0.3.1+) can raise displayed FPS.";
                result.Reasons.Add(OldWolfScopeQuote);
                result.Reasons.Add("Frame generation requires Old Wolf 0.3.1 or newer and stays experimental with explicit opt-in.");
                return result;
            }

            if (gpu == GpuGeneration.Unknown)
            {
                result.Verdict = RuntimeVerdict.Unknown;
                result.IsLaunchAllowed = true;
                result.Summary = "GPU generation could not be identified. Old Wolf is upstream-tested on RX 580 8 GB only - other DirectX 12 cards may work, nothing promised.";
                result.Reasons.Add("Adapter could not be classified by MANJAR; no capability was invented.");
                return result;
            }

            result.Verdict = RuntimeVerdict.Experimental;
            result.IsLaunchAllowed = true;
            result.Summary = "This GPU is outside the upstream test scope. Old Wolf is tested on RX 580 8 GB only; other DirectX 12 cards may work, nothing promised.";
            result.Reasons.Add(OldWolfScopeQuote);
            return result;
        }

        private static RuntimeCapabilityResult EvaluateLarp(GpuGeneration gpu, string version, RuntimeCapabilityResult result)
        {
            result.SourceNote = "LarpCity release notes v1.2.3-amd.1 and issues #417/#703 (checked 2026-12-09).";
            result.Requirements.Add("DirectX 12 hardware mesh shaders (Turing/RDNA 2 class or newer)");

            var label = string.IsNullOrWhiteSpace(version) ? "LarpCity" : "LarpCity " + version;

            if (gpu == GpuGeneration.AmdPolaris || gpu == GpuGeneration.AmdVegaOrRdna1 || gpu == GpuGeneration.NvidiaPreTuring)
            {
                result.Verdict = RuntimeVerdict.Blocked;
                result.IsLaunchAllowed = false;
                result.Title = label + " is not compatible with this GPU";
                result.Summary = "This GPU has no hardware mesh shaders. LarpCity refuses mesh pipelines on such GPUs, so the game would show missing or black output. MANJAR blocks the launch and explains instead of letting you hit a black screen.";
                result.Reasons.Add("Upstream release note: \"" + LarpPolarisQuote + "\"");
                result.Reasons.Add("Compute-shader emulation fallback status: " + LarpComputeFallbackStatus);
                result.Reasons.Add("Upstream host refuses pipelines without mesh shaders (log: \"the host GPU has no mesh shaders (or no shader model 6.6)\").");
                return result;
            }

            if (HasHardwareMeshShaders(gpu))
            {
                result.Verdict = RuntimeVerdict.Supported;
                result.IsLaunchAllowed = true;
                result.Title = label + " may be compatible";
                result.Summary = "This GPU generation has hardware mesh shaders. LarpCity can only be offered when the installed build actually supports this GPU and OS - verify the build type (NVIDIA or AMD) before relying on it.";
                result.Reasons.Add("Hardware mesh shaders documented for this GPU generation.");
                result.Reasons.Add("AMD GPUs need the separate AMD test builds; the main releases target NVIDIA on Windows first.");
                return result;
            }

            result.Verdict = RuntimeVerdict.Unknown;
            result.IsLaunchAllowed = false;
            result.Title = label + " capability unknown for this GPU";
            result.Summary = "MANJAR could not classify this adapter against LarpCity's documented requirements. No compatibility is assumed or invented - install the Old Wolf runtime instead, which is upstream-tested on RX 580 8 GB.";
            result.Reasons.Add("GPU generation unknown; LARP requires hardware mesh shaders.");
            return result;
        }
    }
}
