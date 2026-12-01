# DefaultAppLocker API Reference

External contracts are the **CLI subcommands** and the **JSON config/snapshot structures**. Parameters, exit codes and fields come from `DefaultAppLocker.Core`.

---

## 1. CLI

### Mode detection

In `App.OnStartup`, any argument starting with `--` switches to command-line mode without creating a window; after execution `Current.Shutdown(exitCode)` runs.

### Argument parsing

- Only arguments starting with `--` are recognized;
- `--key value` and `--key=value` are both supported (values are trimmed of quotes);
- If the next argument also starts with `--`, the current argument has no value.

### Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Success |
| `1` | Exception (message written to stderr) |
| `2` | Unknown argument (usage written to stderr) |
| `max(1, SetUserFTA exit code)` | Passthrough when applying fails |

### Subcommands

| Command | Argument | Behavior | Success message |
| --- | --- | --- | --- |
| `--capture-snapshot` | optional alias | Scan the current user and create a `SnapshotProfile` | `已保存配置快照：<alias>` |
| `--export-all` | `<path.json>` required | Export snapshots + templates | `已导出全部配置。` |
| `--export-snapshots` | `<path.json>` required | Export snapshots only | `已导出配置快照。` |
| `--export-templates` | `<path.json>` required | Export templates only | `已导出默认应用模板方案。` |
| `--import` | `<path.json>` required | Import a package | `导入完成：N 个快照配置，M 个默认应用模板方案。` |
| `--apply-snapshot` | `<id\|alias\|latest>` required | Merge snapshot with `Config.json` overrides and apply | `已应用配置快照：<alias>` |
| `--apply-template` | `<id\|alias\|latest>` required | Merge current snapshot with template overrides and apply | `已应用默认应用模板方案：<alias>` |
| `--restore` | none | Apply the current `Config.json` snapshot + overrides | `已恢复当前配置快照。` |
| `--lock-monitor` | none | Run one continuous-lock check | `持续锁定检查完成。` |
| `--help` / `--?` | none | Print usage | — |

Selector resolution:

- `latest` → the first item (load order; most recently created first);
- otherwise match `Id` or `Alias` case-insensitively;
- a miss throws and exits with `1`.

### Help text (verbatim)

```text
DefaultAppLocker 命令行用法（任一 -- 参数都会进入命令行模式，不启动 GUI）：

  DefaultAppLocker.exe --capture-snapshot [别名]
      扫描当前用户默认应用关联，并保存为新的配置快照；别名可省略。

  DefaultAppLocker.exe --export-all <path.json>
      导出全部配置快照和默认应用模板方案到指定 JSON 文件。

  DefaultAppLocker.exe --export-snapshots <path.json>
      仅导出配置快照到指定 JSON 文件。

  DefaultAppLocker.exe --export-templates <path.json>
      仅导出默认应用模板方案到指定 JSON 文件。

  DefaultAppLocker.exe --import <path.json>
      从指定 JSON 配置包导入配置快照和默认应用模板方案。

  DefaultAppLocker.exe --apply-snapshot <id|alias|latest>
      使用 SetUserFTA 静默应用指定配置快照；latest 表示最近创建的快照。

  DefaultAppLocker.exe --apply-template <id|alias|latest>
      将指定默认应用模板方案合并到当前快照后使用 SetUserFTA 静默应用；latest 表示最近创建的模板方案。

  DefaultAppLocker.exe --restore
      使用 SetUserFTA 静默恢复 Config.json 中保存的当前快照。

  DefaultAppLocker.exe --lock-monitor
      执行一次“持续锁定”检查：扫描当前默认应用，与 Config.json 当前快照和覆盖合并后目标配置比较；如发现差异，则调用 SetUserFTA 恢复。
      此参数通常由“持续锁定”计划任务定时调用。

  DefaultAppLocker.exe --help
  DefaultAppLocker.exe --?
      显示本命令行帮助。
```

---

## 2. JSON structures

### `DefaultAppSnapshot`

```json
{
  "schemaVersion": "1.0",
  "createdAt": "2026-01-01T00:00:00+08:00",
  "machineName": "PC",
  "userName": "user",
  "associations": [
    {
      "identifier": ".pdf",
      "progId": "MSEdgePDF",
      "kind": 0,
      "applicationName": "Microsoft Edge"
    }
  ]
}
```

| Field | Type | Notes |
| --- | --- | --- |
| `schemaVersion` | string | Always `1.0` |
| `createdAt` | ISO 8601 | Creation time |
| `machineName` | string | `Environment.MachineName` |
| `userName` | string | `Environment.UserName` |
| `associations[].identifier` | string | Extension (with dot) or protocol |
| `associations[].progId` | string | Target ProgId |
| `associations[].kind` | int | `0 = FileExtension`, `1 = Protocol` |
| `associations[].applicationName` | string? | Resolved app name |

> `kind` is serialized by default `System.Text.Json` (enum as number).

### `SnapshotProfile`

```json
{
  "id": "32-hex",
  "alias": "未命名快照",
  "createdAt": "...",
  "updatedAt": null,
  "snapshot": { }
}
```

### `QuickTemplateProfile`

```json
{
  "id": "32-hex",
  "alias": "未命名模板方案",
  "createdAt": "...",
  "overrides": [
    { "identifier": ".pdf", "progId": "MSEdgePDF", "kind": 0, "sourceTemplate": "PDF" }
  ]
}
```

### `AppConfig` (`Config.json`)

```json
{
  "snapshot": { },
  "override": [
    { "identifier": ".txt", "progId": "Notepad++", "kind": 0, "sourceTemplate": null }
  ],
  "settings": {
    "restoreAtLogon": false,
    "continuousLock": false,
    "continuousLockIntervalSeconds": 60,
    "lastSnapshotPath": "",
    "selectedSnapshotProfileId": "",
    "selectedQuickTemplateProfileId": ""
  }
}
```

Property names follow `JsonSerializerDefaults.Web` (camelCase).

### Export package `DefaultAppLockerExportPackage`

```json
{
  "packageType": "DefaultAppLocker",
  "schemaVersion": "1.0",
  "exportedAt": "...",
  "snapshotProfiles": [],
  "templateProfiles": []
}
```

`--export-snapshots` fills only `snapshotProfiles`; `--export-templates` fills only `templateProfiles`.

---

## 3. Scheduled tasks

| Task name | Create command | Delete command |
| --- | --- | --- |
| `DefaultAppLocker Restore At Logon` | `schtasks.exe /Create /F /TN "..." /TR "\"<exe>\" --restore" /SC ONLOGON` | `schtasks.exe /Delete /F /TN "..."` |
| `DefaultAppLocker Continuous Lock` | `schtasks.exe /Create /F /TN "..." /TR "\"<exe>\" --lock-monitor" /SC MINUTE /MO <max(1, seconds/60)>` | `schtasks.exe /Delete /F /TN "..."` |

On delete, a `schtasks` “not found” error or “does not exist” output counts as success.

---

## 4. Registry reads (read-only)

| Purpose | Path | Value |
| --- | --- | --- |
| File extension | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\<ext>\UserChoice` | `ProgId` |
| Protocol | `HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\<protocol>\UserChoice` | `ProgId` |
| App name | `HKCU\Classes\<ProgId>\Application` | `ApplicationName` |

Protocol allowlist: `http`, `https`, `mailto`, `ftp`, `ms-settings`, `msteams`, `tel`, `callto`, `webcal`.

Writes are not performed directly on the registry; they are delegated to `SetUserFTA.exe`.
