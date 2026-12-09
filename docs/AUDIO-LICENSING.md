# Audio Assets and Licensing

MANJAR XBRIDGE v0.3.0 (NEBULA PULSE sound design)

## 1. Origin

Every audio file shipped with MANJAR XBRIDGE is **generated programmatically by the
MANJAR build tooling** (`scripts/make_v030_assets.py`, Python 3 + the standard
`wave`/`math` modules). No external sample packs, no third-party audio, no content
from PlayStation, Xbox, Steam, GTA, Pixabay or any other source is used.

- Generator: `scripts/make_v030_assets.py` (committed to the repository; deterministic
  seeds, reproducible output).
- Format: PCM WAV, 44.1 kHz, 16-bit, mono.
- Status: original works authored for this project.

## 2. File list

| File | Duration | Character |
| --- | --- | --- |
| `Assets/Audio/startup.wav` | 1.15 s | Soft violet swell (rising fifth + shimmer) |
| `Assets/Audio/focus.wav` | 0.07 s | Glass tick |
| `Assets/Audio/navigate.wav` | 0.09 s | Velvet blip |
| `Assets/Audio/select.wav` | 0.24 s | Warm two-note confirm |
| `Assets/Audio/back.wav` | 0.20 s | Descending soft pair |
| `Assets/Audio/notify.wav` | 0.42 s | Gentle bell |
| `Assets/Audio/warning.wav` | 0.40 s | Two muted mid pulses |
| `Assets/Audio/error.wav` | 0.42 s | Low controlled buzz |
| `Assets/Audio/launch.wav` | 1.00 s | Rising engine swell |
| `Assets/Audio/ready.wav` | 0.70 s | Warm chord |
| `Assets/Audio/ambient.wav` | 8.00 s | Seamless loopable pad (optional ambience) |
| `Assets/hero-default.png` | 1920x1080 | Procedurally rendered nebula artwork (same generator) |

## 3. License

The generated audio and artwork are published under the same license as the
MANJAR XBRIDGE source (see the repository LICENSE). You may modify the generator
and rebuild the set; the files are ordinary build artifacts, not licensed
third-party content.

## 4. Attribution requirements

None. Nothing in the audio set is derived from third-party material, so no
external notices or attribution entries are required. The upstream runtimes
(Old Wolf / VIctory-RX580, LarpCity) are covered separately in
`docs/THIRD-PARTY-NOTICES.md`; MANJAR never bundles their binaries.

## 5. Playback behavior

- Interface sounds: WPF `MediaPlayer` pool (3 instances per sound, round-robin),
  preloaded at first use, debounced per `AudioPolicy` (30 ms navigation-grade,
  70 ms everything else). Playback never blocks the UI thread.
- Ambient loop: one dedicated `MediaPlayer`, restarted seamlessly on `MediaEnded`,
  silently disabled on `MediaFailed`. Off by default and off by default in
  low-end visual mode.
