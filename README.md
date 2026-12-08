<div align="center">

<img src="assets/branding/logo-512.png" alt="MANJAR XBRIDGE logo" width="128"/>

# MANJAR XBRIDGE

**v0.1.1 — Foundation & Launcher Core**

*Your Hardware. Your Games. No Limits.*

</div>

---

MANJAR XBRIDGE is a Windows gaming compatibility and performance launcher built for older and low-end PCs. Version 0.1.1 is the first real, working foundation: accurate hardware detection, a safe game library and launch engine, honest performance telemetry, and the modular provider architecture that future compatibility and rendering engines will plug into.

> **v0.1.1 is a startup hotfix.** The v0.1.0 package could crash at launch with a `MetricBar` constructor error. See [docs/RELEASE-NOTES-v0.1.1.md](docs/RELEASE-NOTES-v0.1.1.md) — if you still have the v0.1.0 build, replace it with this one.

This release makes **no fake claims**: no engine is bundled yet, no optimization switch pretends to work, and every value it shows was actually detected on your machine or is displayed as `Unknown`.

## Features (v0.1.1)

- **Dashboard** — CPU / GPU(s) / RAM / VRAM / OS / driver / storage cards, live utilization, selected game and launcher status, system refresh button.
- **Hardware detection engine** — WMI-based (CPU, multiple GPUs, driver versions, VRAM with registry fallback, RAM, OS, disks). Every value carries its detection **source** and **confidence**. Unknown values are shown as `Unknown`, never invented.
- **Game Library** — add games manually, browse for executables, auto-extract the game's own icon (or pick an image), edit/remove entries, persistent library.
- **Launch engine** — safe process launching with optional arguments, working-directory selection, running/exit detection, friendly launch errors, full logging. No DLL injection, no binary patching, no DRM bypass.
- **Performance** — live CPU/RAM (and GPU/VRAM when the Windows "GPU Engine" / "GPU Adapter Memory" counters exist), running-process panel, and the four performance profiles (Low-End / Balanced / Performance / Custom) as **saved definitions only** in v0.1.
- **Compatibility architecture** — `IGameRuntime`, `IGPUCompatibilityProvider`, `IShaderTranslationProvider`, `IMeshShaderEmulationProvider`, `IUpscalerProvider`, `IFrameGenerationProvider` with an honest status registry (`Available` / `Not Installed` / `Unsupported Hardware` / `Not Implemented`).
- **Settings** — clean JSON config under `%LocalAppData%\ManjarXBridge`, automatic backups before every change, corrupted-JSON recovery, theme presets (3 window themes, 4 purple-family accents), window bounds persistence.
- **Logging** — `logs/launcher.log` with size-based rotation (10 archives), credential redaction, live tail page with filters, clear and open-folder actions.
- **UI** — custom dark chrome, purple accent system, rounded cards, responsive layout (sidebar collapses under 980 px), page transitions.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64
- .NET Framework 4.8 runtime (4.8/4.8.1 — preinstalled on both supported systems)
- No administrator privileges required

## Installation

1. Download `ManjarXBridge-v0.1.1-win-x64.zip` from the [Releases](https://github.com/Amirxhossein88/MANJAR-XBRIDGE/releases) page.
2. Extract the folder anywhere (no installer needed).
3. Run `ManjarXBridge.App.exe`.

Application data lives under `%LocalAppData%\ManjarXBridge` (settings, backups, icons, logs, engines folder).

## First steps

1. Open **Game Library → Add game**, browse to a game `.exe` and save. The launcher extracts the game's icon automatically.
2. Select the game and press **Launch** on the Dashboard or Library.
3. Watch live telemetry in **Performance** and pick a performance profile (stored as configuration in v0.1).
4. Check **Compatibility** for the provider architecture and roadmap.
5. Everything the app does is visible in **Logs**.

## Building from source

```bash
dotnet build ManjarXBridge.sln -c Release          # builds all projects
dotnet test tests/ManjarXBridge.Tests -c Release   # runs the test suite (29 tests)
```

Requires the .NET SDK 8 (reference assemblies for .NET Framework 4.8.1 are restored from NuGet automatically). See [docs/BUILDING.md](docs/BUILDING.md).

## Project structure

```
MANJAR-XBRIDGE/
├── src/
│   ├── ManjarXBridge.App/            WPF UI (MVVM, themes, pages, dialogs)
│   ├── ManjarXBridge.Core/           Models, abstractions, MVVM primitives
│   ├── ManjarXBridge.Hardware/       WMI detection + live metrics
│   ├── ManjarXBridge.GameLauncher/   Safe process launcher + icon extraction
│   ├── ManjarXBridge.Compatibility/  Provider interfaces + status registry
│   ├── ManjarXBridge.Configuration/  JSON settings, backups, migrations
│   └── ManjarXBridge.Logging/        Rotating file sink, sanitizer, live sink
├── tests/ManjarXBridge.Tests/        xUnit test suite
├── assets/                           Icons and branding
├── docs/                             Architecture, building, roadmap, limitations
├── examples/                         Example configuration
└── ManjarXBridge.sln
```

## Known limitations (v0.1.1)

Read [docs/KNOWN-LIMITATIONS.md](docs/KNOWN-LIMITATIONS.md). Highlights:

- Compatibility/rendering engines are **architecture only** — nothing runs yet.
- Performance profiles are **stored configuration only** — nothing is applied to the system.
- GPU utilization/VRAM usage depend on Windows performance counters; when absent they show `Not available`.
- WMI `AdapterRAM` is capped at 4 GB; the launcher uses a registry fallback and marks the value's confidence.

## Safety & privacy

- Runs without admin rights; writes only to its own `%LocalAppData%` folder.
- Never injects into other processes, never patches game binaries, never bypasses DRM.
- Logs are sanitized: credential-like strings (`ghp_`, `github_pat_`, passwords) are redacted before writing.

## License

Private project, all rights reserved. Third-party engines, when integrated in future versions, will remain external and will be license-reviewed before any integration.
