<div align="center">

<img src="assets/branding/logo-512.png" alt="MANJAR XBRIDGE logo" width="128"/>

# MANJAR XBRIDGE

**v0.2.0 — GTA VI Runtime Integration & Performance Engine**

*Your Hardware. Your Games. No Limits.*

</div>

---

MANJAR XBRIDGE is a dedicated GTA VI compatibility and performance launcher for
AMD RX 580 8 GB systems (16 GB RAM, Windows 10/11 x64). It integrates the
external **Old Wolf / victory-rx580 runtime** (GPL-3.0-or-later) with honest
hardware detection, memory guidance and real frame-time benchmarking.

This release makes **no fake claims**: no value is shown without a real source,
real FPS and frame-generated display FPS are always reported separately, and the
long-term target — roughly **30 displayed FPS with supported frame generation** —
is a goal, never a promise. No RX 580 gameplay numbers are claimed by this
project; your benchmark reports contain only your own measurements.

## Features (v0.2.0)

- **Dashboard** — GPU / CPU / RAM (total + available) / VRAM / driver / runtime
  version / game install status / compatibility status / REAL FPS / DISPLAY FPS
  / current profile, plus the GTA VI launch area with a readiness checklist.
- **Runtime Engine** — Old Wolf detection, .NET 8 Desktop Runtime check, official
  download with SHA-256 verification, safe extraction, license preservation,
  update checks, uninstall (never touches game files or saves), external
  handoff with Prepare/Play guidance.
- **GTA VI Setup** — select your authorized installation folder, validate
  `game_scarlett_master.exe`, installation health, SSD/free-space checks,
  Page File Advisor and 16 GB memory warnings (experimental, clearly labeled).
- **Performance** — live CPU/RAM/GPU/VRAM/commit telemetry, REAL vs DISPLAY FPS,
  real benchmarks (PresentMon frame times, 1% low, p99, warm-up skip), reports
  as JSON + HTML with a compare table.
- **Graphics Settings** — verified runtime options only: 720p/1664x936/1080p,
  Performance/Balanced/Native, Title 2/3 + Title Native + FSR (with the
  upstream warning), frame generation Off/2X/3X (runtime v0.3.1+, experimental,
  explicit opt-in), stored per runtime version.
- **Hardware detection engine** — WMI + kernel sources (CPU, multiple GPUs with
  PCI device ids, driver versions, VRAM with registry fallback, RAM via
  GlobalMemoryStatusEx fallback, OS, disks). Every value carries its source and
  confidence; Unknown stays Unknown.
- **Logging & diagnostics** — rotating launcher log with credential redaction,
  live tail, Export Diagnostics (JSON report, no game assets or personal files).
- **UI** — the premium dark-purple MANJAR design, status chips with honest
  colors, no fake progress bars, every button does a real operation.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64
- .NET Framework 4.8 runtime (preinstalled on supported systems)
- For the GTA VI runtime: .NET 8 Desktop Runtime (free from Microsoft) and the
  Old Wolf release from the official upstream repository
- Recommended by the upstream runtime: 32 GB RAM and an SSD; 16 GB systems are
  experimental and need a large SSD page file (see the Page File Advisor)
- No administrator privileges required for the launcher itself

## Installation

1. Download `ManjarXBridge-v0.2.0-win-x64.zip` from the
   [Releases](https://github.com/Amirxhossein88/MANJAR-XBRIDGE/releases) page.
2. Extract the folder anywhere (no installer needed).
3. Run `ManjarXBridge.App.exe`.

Application data lives under `%LocalAppData%\ManjarXBridge` (settings, backups,
logs, engines directory, benchmark reports).

## First steps

1. **Runtime Engine** → install Old Wolf from the official upstream release
   (SHA-256 verified automatically), or point MANJAR at an existing install.
2. **GTA VI Setup** → select your authorized game folder; MANJAR validates it
   read-only and shows the memory advisor.
3. **Graphics Settings** → pick RX580 PERFORMANCE as a starting point, then set
   the same values inside Old Wolf.
4. **Dashboard** → LAUNCH GTA VI (opens Old Wolf; you press Prepare and Play).
5. **Performance** → configure PresentMon and run a benchmark before and after
   changes to see REAL and DISPLAY FPS for your own machine.

## Documentation

- [Runtime integration](docs/RUNTIME-INTEGRATION.md)
- [Benchmark guide](docs/BENCHMARK.md)
- [Third-party notices](docs/THIRD-PARTY-NOTICES.md)
- [Known limitations](docs/KNOWN-LIMITATIONS.md)
- [Building from source](docs/BUILDING.md)
- [Configuration reference](docs/CONFIGURATION.md)
- [Test report v0.2.0](docs/TEST-REPORT-v0.2.0.md)
- [Release notes v0.2.0](docs/RELEASE-NOTES-v0.2.0.md)

## Building from source

```bash
dotnet build ManjarXBridge.sln -c Release
dotnet test tests/ManjarXBridge.Tests -c Release
```

Windows x64 Release output: `src/ManjarXBridge.App/bin/Release/net481/`. CI
builds and smoke-launches on Windows for every push; see `.github/workflows/`.

## License and trademarks

MANJAR XBRIDGE is independent software. Third-party components are listed in
[docs/THIRD-PARTY-NOTICES.md](docs/THIRD-PARTY-NOTICES.md). MANJAR never
modifies game files, never bypasses DRM or platform security, never disables
Windows features, and never redistributes the GPL-licensed runtime.
