<div align="center">

<img src="assets/branding/logo-512.png" alt="MANJAR XBRIDGE logo" width="128"/>

# MANJAR XBRIDGE

**v0.3.0 — PROJECT NEBULA: Console Experience & Runtime Intelligence**

*Your Hardware. Your Game. Your World.*

</div>

---

MANJAR XBRIDGE is a dedicated GTA VI compatibility and performance launcher for
AMD RX 580 8 GB systems (16 GB RAM, Windows 10/11 x64). It integrates the
external **Old Wolf / victory-rx580 runtime** (GPL-3.0-or-later) with honest
hardware detection, memory guidance and real frame-time benchmarking.

v0.3.0 turns the launcher into an immersive, controller-friendly **console
experience** - the NEBULA PULSE design - while keeping every v0.2.0 engine intact
and adding genuine runtime intelligence (Old Wolf vs LARP capability gating).

This release makes **no fake claims**: no value is shown without a real source,
real FPS and frame-generated display FPS are always reported separately, and the
long-term target — roughly **30 displayed FPS with supported frame generation** —
is a goal, never a promise. No RX 580 gameplay numbers are claimed by this
project; your benchmark reports contain only your own measurements.

## Features (v0.3.0)

### Console experience (NEBULA PULSE)
- **Console shell** — full-screen console mode plus classic window mode (F11 /
  Control Center toggle), a horizontal section carousel
  (HOME / GTA VI / PERFORMANCE / RUNTIME / GRAPHICS / SETTINGS) with selected-card
  scale + glow, and an animated status rail with REAL FPS, DISPLAY FPS, GPU, RAM,
  profile, runtime and compatibility chips.
- **Cinematic hero (HOME)** — GTA VI hero artwork (built-in original nebula or your
  own selected image), readiness chips, prominent LAUNCH button, last benchmark
  summary and a visual memory-health indicator (Healthy / Caution / Critical).
- **Control Center** — console-style overlay that slides up over any page:
  runtime status, GPU compatibility, RAM available, audio quick controls,
  console-mode toggle, controller status, current profile, Logs and Exit.
  Closes with B / Esc / backdrop click.
- **Animation system** — 15+ storyboard-driven transitions (startup, page
  entrances, carousel focus, card scaling, overlay open/close, telemetry
  changes) with consistent easing and timing tokens. **Reduce Motion** swaps the
  whole motion dictionary for near-instant durations; **Low-end visual mode**
  trims effects for weak GPUs.
- **Sound design** — original, generated console-style interface audio (focus,
  navigation, select, back, notify, warning, error, launch, ready, startup) plus
  an optional seamless ambient loop. Master/interface/ambient volumes, mute-all,
  sound debouncing, non-blocking playback.
- **Full controller support** — XInput navigation (D-pad + left stick with
  hold-repeat), A select / B back / X context / Y quick settings / Start Control
  Center, configurable repeat timing, optional vibration on selection,
  connection/disconnection status. Keyboard and mouse remain complete fallbacks
  (arrows / Enter / Esc / F11). Polling pauses while a game runs - MANJAR never
  intercepts input globally and never competes with the game.

### Runtime intelligence
- **Runtime capability matrix** — genuine compatibility evaluation per GPU
  generation. Old Wolf on Polaris: experimental, allowed, upstream scope quoted.
  **LARP / LarpCity on Polaris, Vega, RDNA 1 and GTX 10-series: blocked with the
  upstream explanation** (no hardware mesh shaders; the compute-shader fallback
  is issue #417, still open with no merged implementation as of v1.3.0). GPUs
  with native mesh shaders (RDNA 2+/Turing+) may be offered LARP only when the
  installed build supports them. Full research with exact quotes:
  [docs/LARP-COMPATIBILITY-RESEARCH.md](docs/LARP-COMPATIBILITY-RESEARCH.md).
- **Live telemetry charts** — GPU/RAM utilization history (last 90 samples)
  rendered by a lightweight WPF chart; frame-time data appears only from a real
  PresentMon capture, never animated from invented values.

### Everything from v0.2.0 (preserved)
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
- **Hardware detection engine** — WMI + kernel sources. Every value carries its
  source and confidence; Unknown stays Unknown.
- **Logging & diagnostics** — rotating launcher log with credential redaction,
  live tail, Export Diagnostics (JSON report, no game assets or personal files).

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64
- .NET Framework 4.8 runtime (preinstalled on supported systems)
- For the GTA VI runtime: .NET 8 Desktop Runtime (free from Microsoft) and the
  Old Wolf release from the official upstream repository
- Recommended by the upstream runtime: 32 GB RAM and an SSD; 16 GB systems are
  experimental and need a large SSD page file (see the Page File Advisor)
- No administrator privileges required for the launcher itself
- Controller (optional): any XInput-compatible gamepad

## Installation

1. Download `ManjarXBridge-v0.3.0-win-x64.zip` from the
   [Releases](https://github.com/Amirxhossein88/MANJAR-XBRIDGE/releases) page.
2. Extract the folder anywhere (no installer needed).
3. Run `ManjarXBridge.App.exe`.

Application data lives under `%LocalAppData%\ManjarXBridge` (settings, backups,
logs, engines directory, benchmark reports).

## First steps

1. **RUNTIME** → install Old Wolf from the official upstream release
   (SHA-256 verified automatically), or point MANJAR at an existing install.
2. **GTA VI** → select your authorized game folder; MANJAR validates it
   read-only and shows the memory advisor.
3. **GRAPHICS** → pick RX580 PERFORMANCE as a starting point, then set the same
   values inside Old Wolf.
4. **HOME** → LAUNCH GTA VI (opens Old Wolf; you press Prepare and Play). Press
   Y/Start at any time for the Control Center, F11 for fullscreen.
5. **PERFORMANCE** → configure PresentMon and run a benchmark before and after
   changes to see REAL and DISPLAY FPS for your own machine.

## Documentation

- [NEBULA PULSE design system](docs/DESIGN-SYSTEM.md)
- [Controller, keyboard and mouse](docs/CONTROLLER.md)
- [Audio assets and licensing](docs/AUDIO-LICENSING.md)
- [LARP compatibility research](docs/LARP-COMPATIBILITY-RESEARCH.md)
- [Runtime integration](docs/RUNTIME-INTEGRATION.md)
- [Benchmark guide](docs/BENCHMARK.md)
- [Third-party notices](docs/THIRD-PARTY-NOTICES.md)
- [Known limitations](docs/KNOWN-LIMITATIONS.md)
- [Building from source](docs/BUILDING.md)
- [Configuration reference](docs/CONFIGURATION.md)
- [Test report v0.3.0](docs/TEST-REPORT-v0.3.0.md)
- [Release notes v0.3.0](docs/RELEASE-NOTES-v0.3.0.md)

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
Windows features, and never redistributes the GPL-licensed runtime. All
interface sounds and the default artwork are original generated content
([docs/AUDIO-LICENSING.md](docs/AUDIO-LICENSING.md)).
