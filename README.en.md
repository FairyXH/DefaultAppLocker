<div align="center">
<h1>DefaultAppLocker</h1>
<p>A lightweight tool to capture, restore, compare and lock default-app associations for the current Windows user</p>
<img alt=".NET" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white"> <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-512BD4"> <img alt="Windows" src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white"> <img alt="Version" src="https://img.shields.io/badge/Version-1.0.4-blue"> <img alt="License" src="https://img.shields.io/badge/License-GPL--3.0-blue">
</div>

<p align="center">
🇨🇳 <a href="./README.md">简体中文</a> | 🇺🇸 <a href="./README.en.md">English</a>
</p>

## Table of Contents

- [Introduction](#introduction)
- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick Start](#quick-start)
- [Usage](#usage)
- [How It Works](#how-it-works)
- [Unlocking](#unlocking)
- [API Reference](#api-reference)
- [Configuration](#configuration)
- [Project Structure](#project-structure)
- [FAQ](#faq)
- [Contributing](#contributing)
- [License](#license)

## Introduction

**DefaultAppLocker** manages default-app associations for file extensions and protocols for the current Windows user: it scans the current state, saves snapshots, diffs configurations, restores them, and “locks” associations back to a target via scheduled tasks at logon or on an interval.

A naming clarification: this project does **not** use Windows AppLocker policy (and does not write the `AppLocker` CSP or Group Policy). It:

1. Reads `UserChoice\ProgId` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\*` and `...\Shell\Associations\UrlAssociations\*`;
2. Generates a temporary config file from the target associations and invokes `SetUserFTA.exe` from the same directory;
3. Uses `schtasks.exe` to create two per-user scheduled tasks for “restore at logon” and “continuous lock”.

> [!WARNING]
> This tool modifies the current user's default-app associations and creates scheduled tasks running as the current user. Before enabling “restore at logon” or “continuous lock”, verify the target snapshot and save a snapshot of the current state first. A wrong snapshot will be written back repeatedly, which looks like “default apps cannot be changed”.

## Features

| Capability | Notes |
| --- | --- |
| Scan | Enumerates `UserChoice` for file extensions and 9 protocols under `HKCU` |
| Snapshots | Save, name and manage multiple JSON snapshots |
| Compare | Compares only entries present in the target snapshot, reporting `ProgId` diffs |
| Restore | Generates a SetUserFTA config and applies it silently |
| Quick templates | Browser, PDF, image, video, audio, text and Office |
| Template profiles | Save a set of overrides as a reusable profile |
| Restore at logon | `ONLOGON` task running `--restore` |
| Continuous lock | Task every N minutes running `--lock-monitor`, restoring on diffs |
| Import/export | One JSON package containing snapshots and template profiles |
| CLI | Every mode runs silently without the GUI |
| Tests | xUnit tests plus `scripts\Run-Regression.ps1` |

## Requirements

| Item | Requirement |
| --- | --- |
| OS | Windows 10 / 11 |
| Runtime | .NET 8 Desktop Runtime (framework-dependent publish) |
| Build | .NET 8 SDK |
| External tool | `SetUserFTA.exe` next to the main executable (required to apply) |
| Privileges | Current-user rights; creating scheduled tasks needs no Administrator |

## Installation

<details>
<summary>Expand build and publish steps</summary>

```powershell
# Build
dotnet build .\DefaultAppLocker.slnx -c Release -v:minimal

# Test
dotnet test .\DefaultAppLocker.slnx -c Release -v:minimal

# Publish (framework-dependent, single-file disabled)
dotnet publish .\DefaultAppLocker\DefaultAppLocker.csproj `
  -c Release `
  -r win-x64 `
  --self-contained false `
  -p:PublishSingleFile=false `
  -o .\publish\win-x64
```

The publish directory needs at least:

```text
DefaultAppLocker.exe
DefaultAppLocker.Core.dll
SetUserFTA.exe
```

Without `SetUserFTA.exe`, scanning/snapshots/comparison/templates still work, but associations cannot be applied.

</details>

## Quick Start

```powershell
# 1. Save the current state
.\DefaultAppLocker.exe --capture-snapshot "Clean Windows Setup"

# 2. Pick default apps in the GUI (or use a quick template), then save a target snapshot

# 3. Apply a snapshot
.\DefaultAppLocker.exe --apply-snapshot latest

# 4. Apply a template profile
.\DefaultAppLocker.exe --apply-template latest

# 5. Export a backup
.\DefaultAppLocker.exe --export-all .\DefaultAppLocker-Backup.json
```

In the GUI you can scan, select and apply directly; checking “restore at logon” or “continuous lock” creates the corresponding scheduled task immediately.

## Usage

### Snapshots and templates

- A snapshot (`SnapshotProfile`) stores a complete association set;
- A template profile (`QuickTemplateProfile`) stores only overrides, merged with the current snapshot in `Config.json` at apply time;
- `--apply-snapshot` applies “snapshot + overrides”; `--apply-template` applies “current snapshot + template overrides”;
- Selectors accept `id`, `alias` or `latest`.

### Continuous lock

- Creates the scheduled task `DefaultAppLocker Continuous Lock`, running `--lock-monitor` every `ContinuousLockIntervalSeconds` (minimum 60, minute granularity);
- Each check scans current associations and compares them with “snapshot + overrides”; SetUserFTA runs only when diffs exist;
- Comparison **only covers entries present in the target snapshot**; associations absent from the target are not deleted.

### Restore at logon

- Creates the scheduled task `DefaultAppLocker Restore At Logon`, running `--restore` at logon;
- The task stores the current EXE's absolute path; after moving the program, toggle the option again to refresh it.

### Import/export

```powershell
.\DefaultAppLocker.exe --export-all .\backup.json
.\DefaultAppLocker.exe --export-snapshots .\snapshots.json
.\DefaultAppLocker.exe --export-templates .\templates.json
.\DefaultAppLocker.exe --import .\backup.json
```

Package shape:

```json
{
  "packageType": "DefaultAppLocker",
  "schemaVersion": "1.0",
  "exportedAt": "...",
  "snapshotProfiles": [],
  "templateProfiles": []
}
```

## How It Works

```mermaid
graph TD
    A[GUI / CLI] --> B[RegistryDefaultAppScanner]
    A --> C[AssociationService merge and compare]
    C --> D[SetUserFtaService]
    D --> E[SetUserFTA.exe]
    E --> F[HKCU UserChoice]
    A --> G[ConfigurationStore JSON]
    A --> H[LockingService]
    H --> I[schtasks.exe scheduled tasks]
    I -->|--restore / --lock-monitor| A
```

> Module diagram (experimental); `DefaultAppLocker.Core` is authoritative.

**Scan scope**

| Category | Registry path |
| --- | --- |
| File extensions | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\<ext>\UserChoice` |
| Protocols | `HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\<protocol>\UserChoice` |

Protocols are fixed: `http`, `https`, `mailto`, `ftp`, `ms-settings`, `msteams`, `tel`, `callto`, `webcal`.

Application names resolve from `HKCU/HKCR\<ProgId>\Application` → `ApplicationName`, falling back to the default value of `<ProgId>`.

**Apply pipeline**

1. Sort all non-empty `ProgId` entries in the target snapshot;
2. Emit one `<extension-or-protocol>, <ProgId>` line per entry;
3. Write `%TEMP%\DefaultAppLocker-<guid>.txt` as UTF-8 without BOM;
4. Run `SetUserFTA.exe "<config file>"`;
5. Exit code 0 means success and the temp file is deleted; otherwise the path is kept for diagnosis;
6. Old `DefaultAppLocker-*.txt` files from over a day ago are cleaned up.

**Scheduled tasks**

| Task name | Trigger | Arguments |
| --- | --- | --- |
| `DefaultAppLocker Restore At Logon` | `ONLOGON` | `--restore` |
| `DefaultAppLocker Continuous Lock` | `MINUTE /MO N` | `--lock-monitor` |

Both are created with `schtasks.exe /Create /F` and removed with `/Delete /F`; a missing task is treated as success on delete.

## Unlocking

This is the most important operational path. Choose what you need:

### 1. Turn the switches off in the GUI (recommended)

Uncheck:

- “Restore default apps at logon”
- “Continuous lock (low-frequency scheduled task)”

Each toggle calls `LockingService`:

- `SetRestoreAtLogonAsync(false)` → `schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"`
- `SetContinuousLockAsync(false, ...)` → `schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"`

### 2. Delete the tasks from a shell

```powershell
schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"
schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"
```

### 3. Restore Windows default associations

Deleting the tasks only stops further locking; it does not revert associations already written. Restore by any of:

- Re-select apps in Windows Settings → Apps → Default apps;
- Apply a snapshot captured before locking: `DefaultAppLocker.exe --apply-snapshot <id|alias|latest>`;
- Use the Windows “Reset default apps” option (entry point varies by version).

### 4. Remove the tool entirely

```powershell
schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"
schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"
Remove-Item -Recurse -Force "$env:AppData\DefaultAppLocker"
```

Deleting the config directory loses snapshots and templates; export with `--export-all` first if you need them.

> [!WARNING]
> Do not delete only the EXE while leaving the scheduled tasks: the tasks will fail to find the executable but remain registered. Clean them with `schtasks /Delete` first.

## API Reference

Public interfaces are the CLI subcommands (10) and the config/snapshot JSON structures. Full parameters, exit codes and fields are in [`docs/API.en.md`](./docs/API.en.md).

| Command | Notes |
| --- | --- |
| `--capture-snapshot [alias]` | Scan and save a new snapshot |
| `--export-all <path.json>` | Export all snapshots and templates |
| `--export-snapshots <path.json>` | Export snapshots only |
| `--export-templates <path.json>` | Export templates only |
| `--import <path.json>` | Import a package |
| `--apply-snapshot <id\|alias\|latest>` | Apply a snapshot |
| `--apply-template <id\|alias\|latest>` | Apply a template profile |
| `--restore` | Restore the current snapshot in `Config.json` |
| `--lock-monitor` | Run one continuous-lock check |
| `--help` / `--?` | Show help |

## Configuration

Config root precedence:

1. Environment variable `DEFAULTAPPLOCKER_CONFIG_ROOT`;
2. `%AppData%\DefaultAppLocker\`.

Layout:

```text
%AppData%\DefaultAppLocker\
├─ Config.json
├─ Snapshots\
│  └─ Default.json
├─ SnapshotProfiles\
├─ QuickProfiles\
└─ Logs\
```

Key `AppConfig` fields:

| Field | Notes |
| --- | --- |
| `Snapshot` | Current target snapshot |
| `Override` | Override list |
| `Settings.RestoreAtLogon` | Restore-at-logon switch |
| `Settings.ContinuousLock` | Continuous-lock switch |
| `Settings.ContinuousLockIntervalSeconds` | Check interval, minimum 60 |
| `Settings.SelectedSnapshotProfileId` | Snapshot selected in the GUI |
| `Settings.SelectedQuickTemplateProfileId` | Template selected in the GUI |

No database; everything is JSON.

## Project Structure

```text
DefaultAppLocker/
├── DefaultAppLocker/            # WPF UI (App.xaml, MainWindow, MainViewModel)
├── DefaultAppLocker.Core/
│   ├── AppCandidateDiscovery.cs # Candidate app discovery
│   ├── CommandLine.cs           # CLI parsing and execution
│   ├── LockingService.cs        # Scheduled tasks and lock checks
│   ├── Models.cs                # Snapshot, template and config models
│   ├── Services.cs              # Scanner, store, merge, SetUserFTA
│   └── Templates.cs             # Seven quick templates and ProgId resolution
├── DefaultAppLocker.Tests/      # xUnit tests
├── scripts/Run-Regression.ps1   # CLI regression
├── DefaultAppLocker.slnx
├── LICENSE                      # GPL-3.0
└── build.ps1                    # Build/publish/GitHub Release
```

## FAQ

**Q: Why is it called “Locker” but does not use AppLocker?**
The name refers to “locking default apps”. The implementation writes `UserChoice` via SetUserFTA and restores on a schedule; no AppLocker policy is involved.

**Q: Applying a snapshot does nothing.**
Ensure `SetUserFTA.exe` sits next to `DefaultAppLocker.exe`, and check `SetUserFTA ExitCode` in `%AppData%\DefaultAppLocker\Logs\`.

**Q: My default apps are reverted after changing them.**
Continuous lock or restore-at-logon is still active. Delete the tasks as described in [Unlocking](#unlocking).

**Q: Continuous lock reports the same diff every minute.**
Comparison covers only target entries; if the target contains associations this system cannot create, SetUserFTA cannot apply them and the diff persists. Fix or remove that entry.

**Q: Restore at logon broke after moving the program.**
The task stores the old absolute path. Toggle “restore at logon” once to refresh it.

**Q: Can I change the config directory?**
Use `DEFAULTAPPLOCKER_CONFIG_ROOT` for isolated tests; changing it in normal use is not recommended.

## Contributing

1. Keep core logic in `DefaultAppLocker.Core`; the UI only binds;
2. Changes to scan scope or protocol lists must update the snapshot schema and tests;
3. Before committing:

   ```powershell
   dotnet test .\DefaultAppLocker.slnx -c Release -v:minimal
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-Regression.ps1
   ```

4. Never commit real configuration or logs from `%AppData%`.

## License

GPL-3.0. See [`LICENSE`](./LICENSE) at the repository root.
