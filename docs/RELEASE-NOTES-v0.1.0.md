# MANJAR XBRIDGE v0.1.0 — Foundation & Launcher Core

*Your Hardware. Your Games. No Limits.*

The first real, working version of the launcher. This release is a reliable, polished, modular foundation — with zero fake features.

## What's inside

- **Hardware detection engine** (WMI): CPU, multiple GPUs, driver versions, VRAM with registry fallback, RAM, OS, storage. Every value reports its source and confidence; unknown values display as `Unknown`.
- **Dashboard** with live utilization, system cards, selected game and launch button.
- **Game Library**: manual registration of Windows executables, automatic icon extraction, edit/remove, persistent library.
- **Launch engine**: safe process start with arguments/working directory, running/exit detection, friendly error mapping, full logging. No injection, no patching, no DRM bypass.
- **Performance page**: live CPU/RAM (GPU/VRAM when Windows counters exist), running process panel, and the four performance profiles as saved definitions only.
- **Compatibility architecture**: `IGameRuntime`, `IGPUCompatibilityProvider`, `IShaderTranslationProvider`, `IMeshShaderEmulationProvider`, `IUpscalerProvider`, `IFrameGenerationProvider` + honest status registry (`Available` / `Not Installed` / `Unsupported Hardware` / `Not Implemented`).
- **Settings**: JSON config under `%LocalAppData%\ManjarXBridge`, automatic backups, corruption recovery, 3 window themes, 4 purple accents, window persistence.
- **Logging**: rotating `logs/launcher.log`, credential redaction, live log page.
- **UI**: custom dark chrome, purple accent system, rounded cards, responsive sidebar, page transitions. Runs without administrator rights.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64
- .NET Framework 4.8 runtime (preinstalled on supported systems)

## Install

1. Download `ManjarXBridge-v0.1.0-win-x64.zip` below.
2. Extract anywhere.
3. Run `ManjarXBridge.App.exe`.

## Known limitations

See [docs/KNOWN-LIMITATIONS.md](https://github.com/Amirxhossein88/MANJAR-XBRIDGE/blob/main/docs/KNOWN-LIMITATIONS.md): no compatibility/rendering engine runs yet, performance profiles are configuration only, GPU telemetry depends on Windows counters.

## Verification

- 29 unit tests passing (settings persistence, logging rotation + sanitizer, provider honesty, core models).
- CI builds the solution on a Windows runner and smoke-launches the packaged exe before publishing this release.
