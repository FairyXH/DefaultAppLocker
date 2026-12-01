<div align="center">
<h1>DefaultAppLocker</h1>
<p>保存、恢复、比较并锁定 Windows 当前用户默认应用关联的轻量工具</p>
<img alt=".NET" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white"> <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-512BD4"> <img alt="Windows" src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white"> <img alt="Version" src="https://img.shields.io/badge/Version-1.0.4-blue"> <img alt="License" src="https://img.shields.io/badge/License-GPL--3.0-blue">
</div>

<p align="center">
🇨🇳 <a href="./README.md">简体中文</a> | 🇺🇸 <a href="./README.en.md">English</a>
</p>

## 目录

- [简介](#简介)
- [特性](#特性)
- [环境要求](#环境要求)
- [安装](#安装)
- [快速开始](#快速开始)
- [使用说明](#使用说明)
- [工作原理](#工作原理)
- [解除锁定](#解除锁定)
- [API 参考](#api-参考)
- [配置](#配置)
- [项目结构](#项目结构)
- [常见问题](#常见问题)
- [贡献](#贡献)
- [许可证](#许可证)

## 简介

**DefaultAppLocker** 管理当前 Windows 用户的文件扩展名与协议默认应用关联：扫描现状、保存快照、比较差异、恢复配置，并通过计划任务在登录时或定时把关联「锁」回目标配置。

需要澄清命名：本项目**不使用** Windows AppLocker 策略（也不写 `AppLocker` CSP/组策略），而是：

1. 读取 `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\*` 与 `...\Shell\Associations\UrlAssociations\*` 下的 `UserChoice\ProgId`；
2. 把目标关联生成为临时配置文件，调用同目录的 `SetUserFTA.exe` 写回；
3. 通过 `schtasks.exe` 创建两个当前用户计划任务实现「登录恢复」与「持续锁定」。

> [!WARNING]
> 本工具会修改当前用户的默认应用关联，并创建以当前用户身份运行的计划任务。启用「登录后自动恢复」或「持续锁定」前，务必确认目标快照正确，并先保存一份当前状态快照。错误的快照会被反复写回，表现为「默认应用改不掉」。

## 特性

| 能力 | 说明 |
| --- | --- |
| 扫描 | 枚举 `HKCU` 下文件扩展名与 9 个协议的 `UserChoice` |
| 快照 | 保存、命名、管理多个 JSON 快照 |
| 比较 | 只比较目标快照中的条目，输出 `ProgId` 差异 |
| 恢复 | 生成 SetUserFTA 配置并静默应用 |
| 快捷模板 | 浏览器、PDF、图片、视频、音频、文本、Office 七类 |
| 模板方案 | 把一组覆盖项保存为可复用方案 |
| 登录自动恢复 | 计划任务 `ONLOGON` 执行 `--restore` |
| 持续锁定 | 计划任务每 N 分钟执行 `--lock-monitor`，发现差异即恢复 |
| 导入/导出 | 单 JSON 配置包，包含快照与模板方案 |
| CLI | 全部模式静默运行，不启动 GUI |
| 测试 | xUnit 单元测试 + `scripts\Run-Regression.ps1` 回归 |

## 环境要求

| 项 | 要求 |
| --- | --- |
| 操作系统 | Windows 10 / 11 |
| 运行时 | .NET 8 Desktop Runtime（框架依赖发布） |
| 构建 | .NET 8 SDK |
| 外部工具 | `SetUserFTA.exe` 与主程序同目录（应用配置必需） |
| 权限 | 当前用户权限即可；创建计划任务不需要管理员 |

## 安装

<details>
<summary>展开构建与发布步骤</summary>

```powershell
# 构建
dotnet build .\DefaultAppLocker.slnx -c Release -v:minimal

# 测试
dotnet test .\DefaultAppLocker.slnx -c Release -v:minimal

# 发布（框架依赖，单文件关闭）
dotnet publish .\DefaultAppLocker\DefaultAppLocker.csproj `
  -c Release `
  -r win-x64 `
  --self-contained false `
  -p:PublishSingleFile=false `
  -o .\publish\win-x64
```

发布目录至少需要：

```text
DefaultAppLocker.exe
DefaultAppLocker.Core.dll
SetUserFTA.exe
```

没有 `SetUserFTA.exe` 时，扫描/快照/比较/模板仍可用，但无法真正写入默认应用。

</details>

## 快速开始

```powershell
# 1. 保存当前状态
.\DefaultAppLocker.exe --capture-snapshot "Clean Windows Setup"

# 2. 打开 GUI 选择默认应用（或使用快捷模板），再保存目标快照

# 3. 应用某个快照
.\DefaultAppLocker.exe --apply-snapshot latest

# 4. 应用模板方案
.\DefaultAppLocker.exe --apply-template latest

# 5. 导出备份
.\DefaultAppLocker.exe --export-all .\DefaultAppLocker-Backup.json
```

GUI 模式下直接在窗口中扫描、选择、应用；勾选「登录后自动恢复默认应用配置」或「持续锁定」会立即创建对应计划任务。

## 使用说明

### 快照与模板

- 快照（`SnapshotProfile`）保存一份完整关联集合；
- 模板方案（`QuickTemplateProfile`）只保存覆盖项，应用时与 `Config.json` 中的当前快照合并；
- `--apply-snapshot` 使用「快照 + 覆盖项」合并结果；`--apply-template` 使用「当前快照 + 模板覆盖项」合并结果；
- 选择器支持 `id`、`alias` 或 `latest`。

### 持续锁定

- 勾选后创建计划任务 `DefaultAppLocker Continuous Lock`，按 `ContinuousLockIntervalSeconds`（最小 60 秒，任务按分钟粒度）运行 `--lock-monitor`；
- 每次检查扫描当前关联，与「快照 + 覆盖项」比较；有差异才调用 SetUserFTA 恢复，无差异直接返回；
- 比较**只覆盖目标快照里存在的条目**，不会删除目标中没有的现有关联。

### 登录自动恢复

- 勾选后创建计划任务 `DefaultAppLocker Restore At Logon`，登录时执行 `--restore`；
- 任务主体是当前 EXE 的绝对路径，移动程序后需要重新勾选以刷新路径。

### 导入/导出

```powershell
.\DefaultAppLocker.exe --export-all .\backup.json
.\DefaultAppLocker.exe --export-snapshots .\snapshots.json
.\DefaultAppLocker.exe --export-templates .\templates.json
.\DefaultAppLocker.exe --import .\backup.json
```

导出包结构：

```json
{
  "packageType": "DefaultAppLocker",
  "schemaVersion": "1.0",
  "exportedAt": "...",
  "snapshotProfiles": [],
  "templateProfiles": []
}
```

## 工作原理

```mermaid
graph TD
    A[GUI / CLI] --> B[RegistryDefaultAppScanner]
    A --> C[AssociationService 合并与比较]
    C --> D[SetUserFtaService]
    D --> E[SetUserFTA.exe]
    E --> F[HKCU UserChoice]
    A --> G[ConfigurationStore JSON]
    A --> H[LockingService]
    H --> I[schtasks.exe 计划任务]
    I -->|--restore / --lock-monitor| A
```

> 模块关系示意（experimental），以 `DefaultAppLocker.Core` 源码为准。

**扫描范围**

| 类别 | 注册表路径 |
| --- | --- |
| 文件扩展名 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\<ext>\UserChoice` |
| 协议 | `HKCU\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\<protocol>\UserChoice` |

协议固定为：`http`、`https`、`mailto`、`ftp`、`ms-settings`、`msteams`、`tel`、`callto`、`webcal`。

应用名解析：先读 `HKCU/HKCR\<ProgId>\Application` 的 `ApplicationName`，否则读 `<ProgId>` 默认值。

**应用流程**

1. 把目标快照中所有非空 `ProgId` 排序；
2. 生成每行 `<扩展名或协议>, <ProgId>` 的文本；
3. 写入 `%TEMP%\DefaultAppLocker-<guid>.txt`（UTF-8 无 BOM）；
4. 执行 `SetUserFTA.exe "<配置文件>"`；
5. 退出码 0 视为成功并删除临时文件，否则保留路径用于排查；
6. 顺带清理一天前的 `DefaultAppLocker-*.txt`。

**计划任务**

| 任务名 | 触发 | 参数 |
| --- | --- | --- |
| `DefaultAppLocker Restore At Logon` | `ONLOGON` | `--restore` |
| `DefaultAppLocker Continuous Lock` | `MINUTE /MO N` | `--lock-monitor` |

均通过 `schtasks.exe /Create /F` 创建，删除用 `/Delete /F`；任务不存在时删除按成功处理。

## 解除锁定

这是本工具最重要的运维路径。按需选择：

### 1. 在 GUI 中关闭开关（推荐）

取消勾选：

- 「登录后自动恢复默认应用配置」
- 「持续锁定（低频计划任务方式）」

每次切换都会调用 `LockingService`：

- `SetRestoreAtLogonAsync(false)` → `schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"`
- `SetContinuousLockAsync(false, ...)` → `schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"`

### 2. 命令行/脚本删除计划任务

```powershell
schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"
schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"
```

### 3. 恢复 Windows 默认关联

删除计划任务只停止「继续锁」，不会自动还原已经写入的关联。恢复方式任选：

- 在 Windows「设置 → 应用 → 默认应用」中重新选择；
- 应用一份在锁定前保存的快照：`DefaultAppLocker.exe --apply-snapshot <id|alias|latest>`；
- 使用系统「重置默认应用」相关设置项（不同 Windows 版本入口不同）。

### 4. 彻底移除本工具

```powershell
schtasks /Delete /F /TN "DefaultAppLocker Restore At Logon"
schtasks /Delete /F /TN "DefaultAppLocker Continuous Lock"
Remove-Item -Recurse -Force "$env:AppData\DefaultAppLocker"
```

删除配置目录后，快照与模板丢失；如需保留请先 `--export-all` 备份。

> [!WARNING]
> 不要只删除 EXE 而保留计划任务：任务会因找不到可执行文件而失败，但任务本身仍存在。请先用 `schtasks /Delete` 清理。

## API 参考

公开接口为 CLI 子命令（10 个）与配置/快照 JSON 结构。完整参数、退出码与 JSON 字段见 [`docs/API.md`](./docs/API.md)。

| 命令 | 说明 |
| --- | --- |
| `--capture-snapshot [别名]` | 扫描并保存新快照 |
| `--export-all <path.json>` | 导出全部快照与模板 |
| `--export-snapshots <path.json>` | 仅导出快照 |
| `--export-templates <path.json>` | 仅导出模板 |
| `--import <path.json>` | 导入配置包 |
| `--apply-snapshot <id\|alias\|latest>` | 应用快照 |
| `--apply-template <id\|alias\|latest>` | 应用模板方案 |
| `--restore` | 恢复 `Config.json` 当前快照 |
| `--lock-monitor` | 执行一次持续锁定检查 |
| `--help` / `--?` | 显示帮助 |

## 配置

配置根目录优先级：

1. 环境变量 `DEFAULTAPPLOCKER_CONFIG_ROOT`；
2. `%AppData%\DefaultAppLocker\`。

目录结构：

```text
%AppData%\DefaultAppLocker\
├─ Config.json
├─ Snapshots\
│  └─ Default.json
├─ SnapshotProfiles\
├─ QuickProfiles\
└─ Logs\
```

`AppConfig` 关键字段：

| 字段 | 说明 |
| --- | --- |
| `Snapshot` | 当前目标快照 |
| `Override` | 覆盖项列表 |
| `Settings.RestoreAtLogon` | 登录恢复开关 |
| `Settings.ContinuousLock` | 持续锁定开关 |
| `Settings.ContinuousLockIntervalSeconds` | 检查间隔，最小 60 |
| `Settings.SelectedSnapshotProfileId` | GUI 选中的快照 |
| `Settings.SelectedQuickTemplateProfileId` | GUI 选中的模板 |

不使用数据库，全部为 JSON 文件。

## 项目结构

```text
DefaultAppLocker/
├── DefaultAppLocker/            # WPF UI（App.xaml、MainWindow、MainViewModel）
├── DefaultAppLocker.Core/
│   ├── AppCandidateDiscovery.cs # 候选应用发现
│   ├── CommandLine.cs           # CLI 解析与执行
│   ├── LockingService.cs        # 计划任务与锁定检查
│   ├── Models.cs                # 快照、模板、配置模型
│   ├── Services.cs              # 扫描、存储、合并、SetUserFTA
│   └── Templates.cs             # 七类快捷模板与 ProgId 解析
├── DefaultAppLocker.Tests/      # xUnit 测试
├── scripts/Run-Regression.ps1   # CLI 自动回归
├── DefaultAppLocker.slnx
├── LICENSE                      # GPL-3.0
└── build.ps1                    # 构建/发布/GitHub Release
```

## 常见问题

**Q：为什么叫 Locker 却不用 AppLocker？**
命名沿用「锁定默认应用」的语义。实际实现是 SetUserFTA 写 `UserChoice` + 计划任务定时恢复，不涉及 AppLocker 策略。

**Q：应用快照没反应？**
确认 `SetUserFTA.exe` 与 `DefaultAppLocker.exe` 同目录；查看 `%AppData%\DefaultAppLocker\Logs\` 中 `SetUserFTA ExitCode`。

**Q：改完默认应用又被改回去？**
持续锁定或登录恢复仍在运行。按[解除锁定](#解除锁定)删除计划任务。

**Q：持续锁定为什么每分钟重复报同一差异？**
比较只覆盖目标快照里的条目；如果目标包含当前系统不存在的关联，SetUserFTA 无法创建，会持续报差异。请修正快照或移除该条。

**Q：移动了程序目录后登录恢复失效？**
计划任务里保存的是旧绝对路径。重新勾选一次「登录后自动恢复」即可刷新。

**Q：配置目录可以改吗？**
测试时用 `DEFAULTAPPLOCKER_CONFIG_ROOT` 指定隔离目录；正常用不建议修改。

## 贡献

1. 核心逻辑放 `DefaultAppLocker.Core`，UI 只做绑定；
2. 修改扫描范围/协议列表需同步更新快照 Schema 与测试；
3. 提交前运行：

   ```powershell
   dotnet test .\DefaultAppLocker.slnx -c Release -v:minimal
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-Regression.ps1
   ```

4. 不要提交 `%AppData%` 下的真实配置或日志。

## 许可证

GPL-3.0，见仓库根目录 [`LICENSE`](./LICENSE)。
