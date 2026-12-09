# Third-Party Notices

MANJAR XBRIDGE itself is original code by the MANJAR XBRIDGE project. It builds
on the following third-party components. Inclusion here does not imply any
warranty; each project keeps its own license.

## Old Wolf / victory-rx580 (external runtime, NOT bundled)

- Source: https://github.com/bymsec/victory-rx580
- License: **GPL-3.0-or-later**
- Authors: bymsec; runtime by Simo, built on Simo's fork of VIctory (Xbox Series
  runtime by Marvisak and contributors), which itself ports work from many
  community projects credited in the upstream release notes.
- Relationship: MANJAR XBRIDGE is an independent launcher. The runtime is
  downloaded by the user from the official upstream release, kept in a separate
  engines directory, and never redistributed by MANJAR. No GPL source code is
  copied into MANJAR. Upstream license files are preserved inside the runtime
  installation folder (`licenses/`).

## PresentMon (optional external benchmark tool, NOT bundled)

- Source: https://github.com/GameTechDev/PresentMon
- License: **MIT** (Copyright (C) 2017-2024 Intel Corporation)
- Relationship: MANJAR can drive PresentMon as an external command-line tool to
  capture frame times via ETW. The user provides the executable (or downloads
  it from the official repository); MANJAR never ships it.

## Newtonsoft.Json

- License: MIT - https://github.com/JamesNK/Newtonsoft.Json
- Used for configuration persistence, release metadata parsing and reports.

## Microsoft .NET / WPF

- .NET Framework 4.8.1 desktop libraries are part of Windows; WPF is used for
  the UI under the Microsoft software license terms.

## Trademarks

- AMD, Radeon and RX are trademarks of Advanced Micro Devices, Inc.
- Intel and PresentMon are trademarks of Intel Corporation.
- "Grand Theft Auto" and "GTA" are trademarks of Take-Two Interactive / Rockstar
  Games. MANJAR XBRIDGE is not affiliated with, endorsed by, or sponsored by
  AMD, Intel, Rockstar Games or Take-Two Interactive. Users must own an
  authorized copy of the game; MANJAR never downloads or distributes game
  content and never interacts with DRM or platform security.
