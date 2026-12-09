# Known limitations (v0.3.0)

Honest, current as of v0.3.0. MANJAR XBRIDGE never hides these behind fake UI.

## Hardware support

- The rx580 runtime line is built and tested upstream on **one PC**: RX 580 8 GB,
  i5-9600K, 32 GB RAM, Windows 10. Other GPUs (even other Polaris cards) are
  recognized by MANJAR but are untested territory - the compatibility page says
  exactly that.
- GPU temperature is **Not available** on AMD Polaris in v0.2: there is no safe
  generic source (AMD ADLX/ADL SDKs are not queried). It is never estimated.
- DirectX feature levels are reported from a documented static capability table
  for GCN4 (Polaris), not from a live D3D12 query. The table states Polaris has
  NO hardware mesh shaders - that is why the external runtime exists.
- The "GPU Engine" / "GPU Adapter Memory" counters do not exist on Windows
  versions without GPU monitoring; on such systems GPU/VRAM show "Not available"
  with the reason logged.

## Memory (16 GB configuration)

- The upstream runtime documents **20-23 GB RAM use** and recommends **32 GB**.
  16 GB systems are experimental: expect paging, stutters, and possible
  failures even with the recommended page file.
- MANJAR monitors and warns but never changes page file settings, never
  terminates applications, and never disables Windows features.
- The runtime's own memory watchdog (when present) is the authority during
  play; MANJAR deliberately implements no competing watchdog.


## Console experience (v0.3.0)

- Controller support uses the documented XInput API. Physical gamepad behavior has
  been verified through the pure mapping layer (unit tests) and the documented API
  surface, but not on a bench of physical controllers - report issues via
  diagnostics.
- The UI screenshot matrix in CI covers the runner's default resolution plus
  fullscreen/windowed captures; the full 720p/1366x768/1080p/1440p matrix is a
  manual verification item, not a CI claim.
- Audio output uses the default Windows device through WPF MediaPlayer. Per-device
  selection and exclusive modes are not offered.
- The live charts show GPU/RAM histories; frame-time lines appear only from a real
  PresentMon capture. MANJAR never animates invented values.
- LARP is offered only to GPUs with hardware mesh shaders and only as information -
  MANJAR integrates no LARP automation because upstream documents none.

## Runtime integration

- Old Wolf is an external GPL program: MANJAR does not bundle, patch, inject or
  automate it. Prepare/Play happen inside the official launcher.
- Settings shown in MANJAR are **stored configuration**; the user applies the
  same values inside Old Wolf. MANJAR does not write Old Wolf's files because
  their on-disk format is not a documented stable interface.
- Frame generation controls appear only when the installed runtime version is
  v0.3.1+ (per upstream release notes) and remain experimental with an explicit
  confirmation.
- SHA-256 verification depends on upstream publishing digests; a release
  without a digest cannot be installed through MANJAR (download manually).

## Benchmark

- Frame-time capture requires PresentMon (external, MIT, not bundled) and
  elevated rights or Performance Log Users membership. Without it, frame
  metrics are honestly "Not available".
- PresentMon's exact CSV columns vary by version; MANJAR maps by header name
  and reports which columns it used. Exotic layouts may map partially.
- Warm-up skipping uses a fixed configured duration; very slow first loads may
  need a larger value in Settings.

## Platform

- Windows 10 22H2 x64 / Windows 11 x64, .NET Framework 4.8 runtime.
- No administrator rights required for the launcher itself (PresentMon asks
  separately with a visible UAC prompt when you enable frame capture).
- Automated tests cover logic (parsing, verification, advisors, profiles) on
  CI. Hardware and runtime behaviour is exercised on real machines; no RX 580
  gameplay performance numbers are claimed by the project.
