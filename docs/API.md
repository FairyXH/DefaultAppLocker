# DefaultAppLocker API 参考

对外契约包括 **CLI 子命令** 与 **JSON 配置/快照结构**。参数、退出码与字段均取自 `DefaultAppLocker.Core` 源码。

---

## 1. CLI

### 模式判定

`App.OnStartup` 中：只要任意参数以 `--` 开头，就进入命令行模式，不创建窗口；执行完毕后 `Current.Shutdown(exitCode)`。

### 参数解析

- 只识别以 `--` 开头的参数；
- 支持 `--key value` 与 `--key=value`（值会去掉首尾引号）；
- 若下一个参数也以 `--` 开头，则当前参数视为无值。

### 退出码

| 退出码 | 含义 |
| --- | --- |
| `0` | 成功 |
| `1` | 异常（消息写入 stderr） |
| `2` | 未知参数（输出用法到 stderr） |
| `max(1, SetUserFTA 退出码)` | 应用失败时透传 |

### 子命令

| 命令 | 参数 | 行为 | 成功消息 |
| --- | --- | --- | --- |
| `--capture-snapshot` | 可选别名 | 扫描当前用户并创建 `SnapshotProfile` | `已保存配置快照：<别名>` |
| `--export-all` | `<path.json>` 必填 | 导出快照 + 模板 | `已导出全部配置。` |
| `--export-snapshots` | `<path.json>` 必填 | 仅导出快照 | `已导出配置快照。` |
| `--export-templates` | `<path.json>` 必填 | 仅导出模板 | `已导出默认应用模板方案。` |
| `--import` | `<path.json>` 必填 | 导入配置包 | `导入完成：N 个快照配置，M 个默认应用模板方案。` |
| `--apply-snapshot` | `<id\|alias\|latest>` 必填 | 合并快照与 `Config.json` 覆盖项后应用 | `已应用配置快照：<别名>` |
| `--apply-template` | `<id\|alias\|latest>` 必填 | 合并当前快照与模板覆盖项后应用 | `已应用默认应用模板方案：<别名>` |
| `--restore` | 无 | 应用 `Config.json` 当前快照 + 覆盖项 | `已恢复当前配置快照。` |
| `--lock-monitor` | 无 | 执行一次持续锁定检查 | `持续锁定检查完成。` |
| `--help` / `--?` | 无 | 打印用法 | — |

选择器解析：

- `latest` → 列表第一项（按加载顺序，即最近创建优先）；
- 否则匹配 `Id` 或 `Alias`（不区分大小写）；
- 找不到抛异常，退出码 `1`。

### 帮助原文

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
      执行一次“持续锁定”检查：扫描当前默认应用，与 Config.json 当前快照和覆盖项合并后的目标配置比较；如发现差异，则调用 SetUserFTA 恢复。
      此参数通常由“持续锁定”计划任务定时调用。

  DefaultAppLocker.exe --help
  DefaultAppLocker.exe --?
      显示本命令行帮助。
```

---

## 2. JSON 结构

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

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `schemaVersion` | string | 固定 `1.0` |
| `createdAt` | ISO 8601 | 创建时间 |
| `machineName` | string | `Environment.MachineName` |
| `userName` | string | `Environment.UserName` |
| `associations[].identifier` | string | 扩展名（含点）或协议 |
| `associations[].progId` | string | 目标 ProgId |
| `associations[].kind` | int | `0 = FileExtension`，`1 = Protocol` |
| `associations[].applicationName` | string? | 解析出的应用名 |

> `kind` 使用默认 `System.Text.Json` 序列化（枚举为数字）。

### `SnapshotProfile`

```json
{
  "id": "32位十六进制",
  "alias": "未命名快照",
  "createdAt": "...",
  "updatedAt": null,
  "snapshot": { }
}
```

### `QuickTemplateProfile`

```json
{
  "id": "32位十六进制",
  "alias": "未命名模板方案",
  "createdAt": "...",
  "overrides": [
    { "identifier": ".pdf", "progId": "MSEdgePDF", "kind": 0, "sourceTemplate": "PDF" }
  ]
}
```

### `AppConfig`（`Config.json`）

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

属性名按 `JsonSerializerDefaults.Web`（camelCase）。

### 导出包 `DefaultAppLockerExportPackage`

```json
{
  "packageType": "DefaultAppLocker",
  "schemaVersion": "1.0",
  "exportedAt": "...",
  "snapshotProfiles": [],
  "templateProfiles": []
}
```

`--export-snapshots` 只填 `snapshotProfiles`；`--export-templates` 只填 `templateProfiles`。

---

## 3. 计划任务

| 任务名 | 创建命令 | 删除命令 |
| --- | --- | --- |
| `DefaultAppLocker Restore At Logon` | `schtasks.exe /Create /F /TN "..." /TR "\"<exe>\" --restore" /SC ONLOGON` | `schtasks.exe /Delete /F /TN "..."` |
| `DefaultAppLocker Continuous Lock` | `schtasks.exe /Create /F /TN "..." /TR "\"<exe>\" --lock-monitor" /SC MINUTE /MO <max(1, 秒/60)>` | `schtasks.exe /Delete /F /TN "..."` |

删除时若 `schtasks` 报「找不到」或输出「不存在」，按成功处理。

---

## 4. 注册表读取（只读）

| 用途 | 路径 | 值 |
| --- | --- | --- |
| 文件扩展名 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\<ext>\UserChoice` | `ProgId` |
| 协议 | `HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\<protocol>\UserChoice` | `ProgId` |
| 应用名 | `HKCU\Classes\<ProgId>\Application` | `ApplicationName` |

协议白名单：`http`、`https`、`mailto`、`ftp`、`ms-settings`、`msteams`、`tel`、`callto`、`webcal`。

写入不直接操作注册表，而是交给 `SetUserFTA.exe`。
