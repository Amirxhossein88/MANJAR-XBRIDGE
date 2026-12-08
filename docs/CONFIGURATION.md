# Configuration

All settings live in a single JSON file:

```
%LocalAppData%\ManjarXBridge\config\settings.json
```

A full example is available at [examples/settings.example.json](../examples/settings.example.json).

## Behavior

- The file is written **atomically**; a timestamped backup is created in `config/backups/` before every save (newest 10 are kept).
- If the file is corrupted, it is quarantined as `settings.corrupt-<timestamp>.json` and defaults are loaded — the launcher never crashes because of bad JSON.
- `Restore latest backup` on the Settings page reverts to the newest backup after validating it.

## Sections

| Section | Keys | Purpose |
| --- | --- | --- |
| `theme` | `windowTheme`, `accent` | `Obsidian` / `Carbon` / `Nebula` and the four accent presets |
| `selectedGameId` | GUID | Last selected game |
| `games` | array | The game library (name, paths, arguments, icon path, timestamps) |
| `performance` | `selectedProfile` | `LowEnd` / `Balanced` / `HighPerformance` / `Custom` — definition only in v0.1 |
| `launch` | `defaultArguments`, `alwaysUseExeDirectory`, `customWorkingDirectory` | Launch defaults |
| `window` | `width`, `height`, `left`, `top`, `isMaximized`, `rememberBounds` | Window persistence |
| `general` | `autoDetectOnStart`, `autoSelectFirstGame`, `liveLogTail` | Behavior toggles |
| `compatibility` | `enginesRootPath` | Root folder scanned for future engines (default `%LocalAppData%\ManjarXBridge\engines`) |

## Data layout

```
%LocalAppData%\ManjarXBridge\
├── config\
│   ├── settings.json
│   ├── backups\settings-backup-<timestamp>.json
│   └── settings.corrupt-<timestamp>.json   (only after a corruption event)
├── icons\                                  extracted/copyed game icons
├── logs\
│   ├── launcher.log
│   └── launcher.log.1 ... launcher.log.10  rotation archives
└── engines\                                future compatibility engines
```

Nothing outside this folder is written; the app never requires elevation.
