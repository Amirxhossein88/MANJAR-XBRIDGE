# MANJAR XBRIDGE v0.2.0 — GTA VI Runtime Integration & Performance Engine

MANJAR XBRIDGE v0.2.0 turns the launcher into a dedicated GTA VI compatibility and
performance tool for AMD RX 580 8 GB systems, integrating the external
[Old Wolf / victory-rx580 runtime](https://github.com/bymsec/victory-rx580)
(GPL-3.0-or-later) with honest measurement - never fabricated numbers.

## What is new in v0.2.0

### Dedicated GTA VI interface
- New main navigation: **Dashboard, GTA VI Setup, Runtime Engine, Performance,
  Graphics Settings, Logs, Settings**. The generic v0.1 pages (Game Library,
  System Info, Compatibility) stay in the codebase but left the main navigation.
- Dashboard shows GPU, CPU, physical RAM, available RAM, VRAM, driver version,
  runtime version, game installation status, compatibility status, REAL FPS,
  DISPLAY FPS and the current profile - every value from a real source or
  displayed as Unknown / Not available.
- Prominent GTA VI launch area with a readiness checklist and a memory warning
  before launch (danger findings must be acknowledged).

### Runtime Engine (Old Wolf integration)
- `OldWolfRuntimeProvider`: detects the installed runtime and its version,
  checks the .NET 8 Desktop Runtime, downloads the **official** release asset
  (`OldWolf-rx580-simo.zip`), verifies SHA-256 against the digest published
  upstream (asset digest field or release notes body), extracts safely
  (path-traversal guarded), preserves upstream license files and offers
  uninstall that never touches game files or saves.
- Honest external handoff: MANJAR opens Old Wolf and shows the Prepare/Play
  steps. It never simulates clicks or claims the runtime did something.
- Capability gates from upstream release notes only: frame generation offered
  from v0.3.1, FSR documented for the rx580 runtime line. No invented toggles.

### Real measurement fixes (community-reported display bugs)
- **GPU utilization N/A fixed**: the launcher now aggregates only `engtype_3D`
  instances of the "GPU Engine" counters and refreshes instance lists
  periodically (instances appear/disappear with processes). Transient counter
  errors no longer permanently disable the metric.
- **VRAM usage N/A fixed**: adapter-level (`luid_*`) instances of
  "GPU Adapter Memory" are used instead of arbitrary per-process instances.
- **Dashboard memory "Unknown" fixed**: RAM total/available now fall back to
  the kernel (GlobalMemoryStatusEx) when WMI fails; commit charge/limit is
  always shown when measurable.

### 16 GB memory mode (experimental, clearly labeled)
- Live kernel memory monitoring (total/available/commit), page file detection
  (Win32_PageFileUsage + automatic-management flag), SSD/HDD media-type probe,
  game process memory, low-memory warnings.
- **Page File Advisor**: explains system-managed vs SSD-based page files and
  the upstream guidance (RAM + page file >= 40 GB; roughly 24 GB or more page
  file for 16-24 GB RAM systems). MANJAR never changes page file settings,
  never kills applications and never proceeds silently past a danger state.

### Graphics Settings (verified options only)
- Output resolution 1280x720 / 1664x936 / 1920x1080, graphics profile
  Performance/Balanced/Native, upscaler Title 2/3, Title Native and FSR (with
  the upstream warning that FSR is much slower on RX 580).
- Frame generation Off / 2X / 3X, gated on the installed runtime version,
  experimental, explicit opt-in, with a confirmation dialog.
- Profiles RX580 PERFORMANCE / RX580 BALANCED / RX580 CUSTOM; stored per
  runtime version. MANJAR stores configuration - the user applies it inside
  Old Wolf; MANJAR never writes runtime files.

### Benchmark engine
- Frame-time capture through **PresentMon** (Intel, MIT, external tool,
  configured by the user) with a tolerant CSV parser: REAL FPS from
  application-rendered frames, DISPLAY FPS from displayed frames, kept strictly
  separate. When no capture is configured, frame metrics honestly show
  "Not available" while system metrics still record.
- Statistics: average real FPS, 1% low, average frame time, 99th percentile
  frame time, GPU utilization, VRAM, RAM, commit, per-process game memory,
  crash events and GPU driver resets (TDR Event 4101).
- Benchmark profiles: 720p Performance, 720p Balanced, 1080p Performance with
  configurable warm-up skip (shader compilation). START/STOP/SAVE plus a
  compare table; reports saved as JSON and readable HTML.

### Diagnostics
- Export Diagnostics builds a report (hardware, runtime version, game
  detection, settings, memory status, last benchmark summary, recent errors)
  as JSON. No game assets, no personal files, no credentials.

## Downloads

1. Download `ManjarXBridge-v0.2.0-win-x64.zip` below.
2. Extract anywhere (no installer, no admin rights required).
3. Run `ManjarXBridge.App.exe`.

## Honest scope

- MANJAR does not bundle the Old Wolf runtime (GPL) and does not modify it.
- No RX 580 hardware benchmark numbers are claimed by the project; all
  gameplay numbers in reports come from the user's own machine.
- The 16 GB RAM configuration is experimental exactly because the upstream
  runtime documents 20-23 GB of RAM use and recommends 32 GB.
- Displayed FPS and real FPS are never merged in any display or report.
