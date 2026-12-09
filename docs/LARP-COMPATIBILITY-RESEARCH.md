# LARP Compatibility Research

MANJAR XBRIDGE v0.3.0 - Runtime Intelligence. Compiled 2026-12-09 from the upstream
project's own publications. Every claim below carries its exact source. Nothing in
this document is estimated, extrapolated or invented by MANJAR.

## 1. What LARP / LarpCity is

LarpCity is a modified version of VIctory - "a compatibility layer that runs an Xbox
Series title natively on Windows from files the user supplies" - that requires
DirectX 12 **hardware Mesh Shaders** for its native rendering path. The repository
contains no game files, code or assets. License: **GPL-3.0-or-later**.

Source: https://github.com/larpcity/larp (main README, checked 2026-12-09).

## 2. Version comparison (all releases within the researched window)

| Tag | Date (UTC) | Target | Key facts |
| --- | --- | --- | --- |
| v1.1.x series | 2026-12-05/06 | NVIDIA + AMD test line | AMD test builds exist from this point on |
| v1.2.3 | 2026-12-07 | Windows **NVIDIA** | "58 community fixes and additions (Windows NVIDIA)". Release notes: "AMD and Linux / Steam Deck: builds with these changes are being prepared and need testers. Stay on v1.2.1 until then." Assets: `larp-v1.2.3-windows-FULL.zip`, `larp-v1.2.3-windows-UPDATE.zip` |
| v1.2.3-amd.1 | 2026-12-07 | Windows AMD (pre-release test) | For RX 9000 cards crashing during shader build (`amdxc64.dll+0x861b9f`). **Polaris statement (verbatim):** "RX 5000 and older cards (RDNA 1, Vega, Polaris) still can't run the game: they have no mesh shaders, which the game needs ( #417 )." Assets: `larp-v1.2.3-amd.1-windows-amd-FULL.zip` / `-UPDATE.zip` |
| v1.2.3-amd.2 | 2026-12-07 | Windows AMD test | FSR FG version pin fix |
| v1.2.4-amd | 2026-12-07 | Windows AMD test | AMD build rebased on the NVIDIA v1.2.4 code + AMD branch (47 community PRs). Release notes state the maintainers "have no AMD card" and it was "only started on an NVIDIA RTX 3070 Ti... no gameplay". **No Polaris/mesh/compute-emulation mention in this release's notes.** Assets: `larp-v1.2.4-amd-windows-amd-FULL.zip` / `-UPDATE.zip` |
| v1.3.0 | 2026-12-09 | NVIDIA + AMD + Linux (Latest) | "One release for every platform". **No mention of Polaris/mesh/compute emulation.** |

Sources: the five GitHub release pages
(https://github.com/larpcity/larp/releases/tag/...) for each tag above.

## 3. NVIDIA versus AMD build differences

- The main release line targets NVIDIA on Windows first (v1.2.3 notes quoted above).
- AMD support ships as separate `[Pre-release Test]` builds, published in parallel
  tags (`-amd`, `-amd.1`, `-amd.2`, `v1.2.4-amd`, `v1.3.0-amd-rc.x`).
- AMD builds carry AMD-specific additions documented by upstream: `fsr_fg_version`
  in options.ini, Anti-Lag 2 (opt-in), RDNA coherent-views fix (#1119), amdxc64
  crash survival (#208), RX 9000 shader-crash fix (#1723), `LARP_EVEN_PACING`,
  `LARP_CORES=ccd`.
- AMD build coverage starts at **RDNA 2** (RX 6000 and newer, plus RX 9000). Vega,
  RDNA 1 and Polaris are explicitly excluded (see section 4).

Sources: v1.2.3, v1.2.3-amd.1, v1.2.4-amd release notes.

## 4. Native Mesh Shader requirements and Polaris compatibility

Upstream release note (v1.2.3-amd.1, verbatim):

> "RX 5000 and older cards (RDNA 1, Vega, Polaris) still can't run the game: they
> have no mesh shaders, which the game needs ( #417 )."

Upstream host behavior (issue #703, maintainer-side explanation, verbatim):

> "There's no fallback on main right now. When a pipeline uses a mesh shader and the
> card reports no mesh shaders or no Shader Model 6.6, larp refuses that pipeline, so
> whatever the game draws with it is simply missing. The check is in
> crates/larp-gpu/src/pipeline/host.rs, with the log message 'the host GPU has no
> mesh shaders (or no shader model 6.6)'."

Consequence for the MANJAR target hardware: **RX 580 / RX 590 / RX 590 GME and every
other Polaris part cannot run LarpCity**. Launching it on such a GPU produces missing
or black output. MANJAR blocks the LARP path on Polaris and explains why instead of
allowing an expected black-screen launch.

## 5. Compute Shader emulation request - issue #417 status

- Title (verbatim): "[Feature] Add compute-shader mesh shader emulation fallback for
  unsupported GPUs".
- Created 2026-12-06 by mjkL1337. Labels: `amd`, `enhancement`, `windows-nvidia`.
- The OP explicitly cites VIctory-RX580 as a reference implementation and requests
  automatic detection of `D3D12_MESH_SHADER_TIER_NOT_SUPPORTED` with a compute
  fallback.
- Maintainer response (vanya890, MEMBER, 2026-12-06, verbatim): "A capability check
  alone will not provide this fallback: the host currently needs a compute
  implementation of the mesh stage semantics (thread/group layout, output topology,
  payload/primitive emission, and the resource bindings) as well as an alternate
  pipeline path. That is a substantial renderer feature, not a small switch around
  `D3D12_MESH_SHADER_TIER_NOT_SUPPORTED`."
- Status at research time: **OPEN, no linked or merged pull requests, no milestone**.
- Community forks referenced in the discussion: `iceboerg00/larp-amd`,
  `Mikulovefirefly/VIctory-GTX1080Ti`, `notsoviktoer/VIctory-GTX10-MeshEmu`.

Source: https://github.com/larpcity/larp/issues/417

## 6. Issue #703

- Title (verbatim): "older cards need mesh shaders or a workaround".
- Created 2026-12-06 by Shing0Sh0ji; **closed as a duplicate of #417** on
  2026-12-07 by MariaHomeless ("Closing as a duplicate of #417, which tracks a
  fallback for GPUs without mesh shader support.").
- Contains the definitive current-state statement quoted in section 4.

Source: https://github.com/larpcity/larp/issues/703

## 7. Is the compute fallback merged on main?

**No.** Evidence chain (checked 2026-12-09):

1. Issue #417 is open with zero cross-referenced PRs.
2. Issue #703 states "There's no fallback on main right now."
3. The open-PR list contains only
   "docs: AMD RDNA 1 is not supported, and why (supersedes #1514)" - the boundary is
   being documented, not removed.
4. Recent main-branch commits (through 2026-12-09) contain no mesh-emulation or
   fallback work; the latest release line (v1.3.0, v1.3.0-amd-rc.x) mentions no
   Polaris/mesh/compute emulation.

## 8. Potential integration approaches evaluated

| Approach | Verdict | Reason |
| --- | --- | --- |
| Bundle or re-distribute LARP binaries with MANJAR | **Rejected** | GPL-3.0-or-later + it does not run on Polaris anyway |
| Offer LARP as an optional download for RX 580 users | **Rejected** | Documented incompatibility; black screen; issue #417 open |
| Offer LARP for GPUs with hardware mesh shaders (RDNA 2+/Turing+) | **Conditional** | Only when the installed build type (NVIDIA vs AMD) actually supports that GPU; the capability matrix (`RuntimeCapabilityMatrix`) gates this |
| Port VIctory-RX580's emulation into LARP | **Not possible for MANJAR to do silently** | Both are GPL-3.0-or-later; a derivative would have to be a separate GPL-compliant component with sources and notices. Upstream maintainers also warn the license and the exact emulated feature subset must be checked before porting (issue #417 response) |
| Wait for LARP compute fallback, then auto-offer | **Supported design** | `RuntimeCapabilityMatrix.LarpComputeFallbackStatus` is a data field; when upstream ships real support, MANJAR can re-evaluate without inventing capabilities |

## 9. The Old Wolf / VIctory-RX580 path (the working Polaris route)

- Repository: https://github.com/bymsec/victory-rx580 - "VIctory fork that runs the
  game on GPUs without mesh shaders, tested on RX 580 8 GB. Old Wolf launcher
  included." License: **GPL-3.0-or-later**.
- Latest release researched: **v0.3.4 "Old Wolf v0.3.4"** (2026-12-08), asset
  `OldWolf-rx580-simo.zip`.
- Scope statement (verbatim from the README): "Tested on AMD Radeon RX 580 8 GB
  only. Other DirectX 12 cards may work, nothing promised."
- Requirements (verbatim): Windows 10/11 64-bit, **32 GB RAM ("16 GB is not
  enough")**, page file, .NET 8 Desktop Runtime. Expected performance "about 10-18"
  real FPS, experimental.
- Automation interface: **none documented**. The README documents a GUI launcher
  only: "Double-click OldWolf.exe", "Click Select... choose the folder that has
  game_scarlett_master.exe in it", "Click Prepare (only the first time)", "Click
  Play". Advanced settings live in the app (Sun shadows, Output resolution,
  upscaler, Memory watchdog). Developer notes mention `rx580/NOTES.md` for
  `VICTORY_*` switches and `rx580/run_rx580.ps1` for source builds - those are
  developer/technical switches, not a documented user-facing automation API, and
  MANJAR does not guess their behavior.
- Therefore MANJAR keeps the **honest external handoff**: open Old Wolf, show the
  detected game path, guide the user through Prepare/Play, track the actual
  processes, never simulate clicks and never claim MANJAR completed a step the
  runtime performed.

## 10. Exact sources used

1. https://github.com/larpcity/larp (README, license)
2. https://github.com/larpcity/larp/releases/tag/v1.2.3
3. https://github.com/larpcity/larp/releases/tag/v1.2.3-amd.1
4. https://github.com/larpcity/larp/releases/tag/v1.2.4-amd
5. https://github.com/larpcity/larp/releases (release list)
6. https://github.com/larpcity/larp/issues/417
7. https://github.com/larpcity/larp/issues/703
8. https://github.com/larpcity/larp/pulls?q=is%3Apr+amd (open PR search)
9. https://github.com/bymsec/victory-rx580 (README, releases)

All quotes were taken from the pages as they appeared on 2026-12-09. Where a page
was ambiguous, this document says so instead of guessing.
