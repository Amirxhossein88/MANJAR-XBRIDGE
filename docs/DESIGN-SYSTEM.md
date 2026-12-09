# NEBULA PULSE - MANJAR XBRIDGE Design System

MANJAR XBRIDGE v0.3.0 introduces **NEBULA PULSE**, an original console-inspired
visual identity. It is inspired by the feel of modern console dashboards (Steam Big
Picture, PS5 Home / Control Center, Xbox Home) but copies no layout, logo, icon or
trademark from any of them. Everything below is implemented in WPF resource
dictionaries - no third-party UI framework, no Electron.

## 1. Visual language

- Deep black and charcoal backgrounds (`#05050B` base, `#0B0B15` surfaces).
- Rich violet / electric purple accents (`#A855F7`, hover `#BE7BFA`).
- Subtle cyan highlights used sparingly (`#67E8F9`) - focus outlines, REAL FPS readouts.
- Atmospheric gradients instead of flat panels (`NebulaBackdropBrush`,
  `NebulaGlowBrush` in `Palette.Nebula.xaml`).
- Carefully controlled translucency (`SurfaceGlassBrush`) - never a full glass stack.
- Large cards, 18 px corner radius, soft glow around the selected item only.
- No excessive neon: glow appears on selection, primary actions and warnings only.
- Premium typography: Segoe UI, 11.5-40 px scale (see `Typography.xaml`).

## 2. Token files

| Token group | File | Contents |
| --- | --- | --- |
| Palette | `Themes/Palette.Nebula.xaml` (default), `Palette.Obsidian`, `Palette.Carbon` | Backgrounds, text, status colors, atmospheric gradients |
| Accent | `Themes/Accent.VioletPulse.xaml` (default), `UltraViolet`, `MagentaStorm`, `IrisBlue` | Accent colors + glow |
| Typography | `Themes/Typography.xaml` | AppText / AppTextSecondary / AppTextDim / H1-H3 / Caption / Mono / BrandWordmark |
| Icons | `Themes/Icons.xaml` | Original path geometries (`Icon.*`) |
| Design tokens | `Themes/DesignTokens.xaml` | Spacing scale, corner-radius scale, easing curves, cyan accent, scrim gradients |
| Motion tokens | `Themes/Motion.Normal.xaml` + `Themes/Motion.Reduced.xaml` | Every animation duration as `Anim.*` resources |

Spacing scale: `Space.XS 4 / S 8 / M 14 / L 22 / XL 32`.
Corner radius scale: `Radius.Button 10 / Tile 14 / Card 18 / Chip 999`.
Easing: `Ease.Out` (Cubic, EaseOut) for entrances, `Ease.InOut` for moves,
`Ease.GentleBack` for hero moments.

## 3. Motion system

Timing targets (Fluent-style deceleration, never linear):

| Interaction | Token | Duration |
| --- | --- | --- |
| Small interactions | `Anim.Instant` / `Anim.Fast` | 100-140 ms |
| Focus transitions | `Anim.Focus` | 180 ms |
| Page transitions | `Anim.Page` | 240 ms |
| Overlay open/close | `Anim.Overlay` | 300 ms |
| Startup | code (Motion.Duration) | 340 ms |

Every storyboard in XAML binds its `Duration` to `{DynamicResource Anim.*}`, so the
**Reduce Motion** setting swaps one merged dictionary (`Motion.Reduced.xaml`) and
re-targets the entire application at once. Code-driven animations ask
`Motion.Duration(ms)`, which scales the same way.

Looping flourishes (glow pulses) do not exist in v0.3.0 by design; the only
continuous visuals are one-shot transitions. **Low-end visual mode** removes the
Control Center shadow depth costs and skips the ambient audio path. When the game
launches, controller polling pauses and the shell performs no background animation.

## 4. Audio interaction tokens

| Event | Sound | Debounce |
| --- | --- | --- |
| Startup | `startup.wav` (soft violet swell) | 70 ms |
| Focus move | `focus.wav` (glass tick) | 30 ms |
| Section navigate | `navigate.wav` (velvet blip) | 30 ms |
| Select / invoke | `select.wav` (warm confirm) + optional rumble | 70 ms |
| Back | `back.wav` (descending) | 70 ms |
| Control Center open | `notify.wav` | 70 ms |
| Warnings / errors | `warning.wav` / `error.wav` | 70 ms |
| Launch / ready | `launch.wav` / `ready.wav` | 70 ms |
| Ambient loop | `ambient.wav` (8 s seamless pad) | off by default |

Volume chain: `MasterVolume x InterfaceVolume` for interface sounds,
`MasterVolume x AmbientVolume x 0.6` for ambience. All logic is pure and unit-tested
(`AudioPolicy` in ManjarXBridge.Configuration). Files: `docs/AUDIO-LICENSING.md`.

## 5. Focus states

- Keyboard/controller focus: `ConsoleFocusVisual` - rounded, cyan dashed outline
  with 4 px offset; visible only while navigating by keyboard or controller.
- Mouse hover: background lift only (no focus ring), so mouse users get a quiet UI.
- Selected carousel card: scale 1.06 + accent border + soft glow (180 ms).

## 6. Console shell anatomy

```
Window (borderless, chrome drag, console/fullscreen mode)
|-- Top bar: brand + version | controller chip | CONTROL CENTER button | caption buttons
|-- Section carousel: HOME / GTA VI / PERFORMANCE / RUNTIME / GRAPHICS / SETTINGS
|-- Page host (fade + slide entrance per navigation)
|-- Status rail: REAL FPS | DISPLAY FPS | GPU | RAM | profile | runtime | compatibility
`-- Control Center overlay (slides up, backdrop dim, closes on B / Esc / backdrop)
```

The hero screen (HOME) shows the cinematic artwork area, readiness chips, the
LAUNCH button, last benchmark summary and the memory-health indicator.
