# Runtime Integration (v0.3.0)

This document describes exactly how MANJAR XBRIDGE integrates with the external
**Old Wolf** launcher and the **VIctory**-based rx580 runtime.

- Upstream project: https://github.com/bymsec/victory-rx580
- License: **GPL-3.0-or-later** (see upstream LICENSE)
- Verified upstream release at the time of this writing: **Old Wolf v0.3.4**
  (asset `OldWolf-rx580-simo.zip`, sha256 published in the release notes)
- Requirement: .NET 8 Desktop Runtime (free from Microsoft), Windows 10/11 x64


## Runtime capability selection (v0.3.0)

MANJAR evaluates each runtime against the detected GPU generation using
`RuntimeCapabilityMatrix` (ManjarXBridge.GtaSupport). Rules come exclusively from
upstream publications - see **docs/LARP-COMPATIBILITY-RESEARCH.md** for the exact
quotes and sources (checked 2026-12-09):

- **Old Wolf / VIctory-RX580** on Polaris: experimental, launch allowed; the
  upstream scope statement ("Tested on AMD Radeon RX 580 8 GB only") is shown.
- **LarpCity (LARP)** on Polaris, Vega, RDNA 1 and GTX 10-series: **blocked** with
  the upstream explanation ("they have no mesh shaders, which the game needs") and
  the compute-fallback status (issue #417 open, no merged PR as of v1.3.0). This
  prevents the documented black-screen outcome instead of allowing it.
- **LarpCity** on RDNA 2+/Turing+ GPUs: offered only when the installed build type
  supports that GPU and OS; never assumed.
- Unknown GPUs: honest "capability unknown" verdict - never invented.

The verdict is data-driven (`LarpComputeFallbackStatus` is a field, not a hard
guess), so when upstream ships a real compute-shader fallback, MANJAR can
re-evaluate without code changes to the gate itself.

## Independence rules (non-negotiable)

1. The runtime stays a **separate program**. MANJAR does not copy GPL source
   into MANJAR, does not link the runtime, and does not bundle its binaries.
2. The runtime lives in its own engines directory
   (`%LocalAppData%\ManjarXBridge\engines\OldWolf` by default, or a folder the
   user selects in Settings).
3. The runtime is installed **by download from the official upstream release**.
   MANJAR verifies SHA-256 against the digest upstream publishes (GitHub asset
   digest field, or the `sha256:...` line in the release notes). An archive
   without a verifiable digest is refused.
4. Upstream license and notice files are preserved into `licenses/` inside the
   installation folder at install time.
5. Uninstall deletes ONLY the runtime folder. The game folder, game data,
   shader caches under the game data and saves are never touched.
6. MANJAR opens Old Wolf as an external process and guides the user through
   **Prepare** and **Play**. MANJAR never injects into Old Wolf, never
   simulates clicks, and never claims a runtime operation succeeded.

## What the provider does

| Capability | Behaviour |
| --- | --- |
| Detect | Scans the engines directory and the custom path for `OldWolf.exe`; reads the version from file metadata or the folder name. |
| .NET 8 check | Folder check (`dotnet\shared\Microsoft.WindowsDesktop.App\8.*`), then `dotnet --list-runtimes` fallback. Result is true/false/unknown, never assumed. |
| Download | Official asset from the latest upstream release with progress reporting. |
| Verify | SHA-256 must match the upstream digest; mismatch aborts and deletes. |
| Extract | Safe extraction with path-traversal, drive-letter and size guards. |
| Update | Reads the latest upstream release; reports "vX -> vY available" when newer (four-part hotfix versions like 0.3.3.1 compare numerically). |
| Uninstall | Removes only the runtime folder after a safety check that it is an Old Wolf installation. |

## Capability gates (from upstream release notes only)

| Feature | Available from | Source |
| --- | --- | --- |
| Frame generation (Off/2x/3x, runs-on selector) | Old Wolf **v0.3.1** | v0.3.1 release notes |
| FSR Quality upscaler | rx580 runtime line (**v0.3.0+**) | upstream README (also warns: much slower on RX 580) |
| Mesh shader emulation | Core purpose of the rx580 runtime | upstream README/NOTES |

MANJAR displays runtime-supported options only. If a future runtime version
changes this table, the gates in `OldWolfCapabilities` must be updated with a
citation.

## The 16 GB RAM configuration

From the upstream README and rx580/NOTES.md:

- The game uses **about 20-23 GB of RAM**; **32 GB** is recommended; 16 GB is
  documented as not enough on its own.
- RAM + page file should be **at least 40 GB** (SSD page file).
- MANJAR therefore marks 16 GB mode **experimental**, warns before launch on
  danger findings, and explains the page file guidance in the advisor - it
  never changes page file settings by itself and never terminates programs.

## What MANJAR does NOT do

- No undocumented command-line parameters or environment variables are sent to
  the runtime. The upstream NOTES.md documents VICTORY_* variables for the
  repository tools, not as a supported automation API for launchers - MANJAR
  does not rely on them.
- No registry tweaks, no Windows service changes, no Defender changes.
- No DRM, authentication or platform-security interaction of any kind.
