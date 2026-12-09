# ShutdownGuard 后续维护手册

## 1. 日常巡检（建议每天/每周一次）

在目标机以管理员身份运行：

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\maintenance.ps1
```

会检查以下 13 项：

- ShutdownGuard 服务是否 Running
- Session 1 是否有守门进程
- 电源按钮 ACSettingIndex 是否为 0
- `ShutdownFast` 是否为 0
- `WaitToKillServiceTimeout` 是否为 60000
- `shutdown.exe` IFEO 是否存在
- `ShutdownGuardSession` / `ShutdownGuardWatchdog` 计划任务是否存在
- `powercfg /requests` 是否包含 ShutdownGuard
- `NoClose` / `NoLockScreen` 是否为 1
- `heartbeat.log` 是否 15 分钟内更新
- 最近 24 小时是否出现过 1074 关机事件
- `SeShutdownPrivilege` 策略是否为空

全部输出 `PASS` 即正常；有 `FAIL` 时运行：

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\maintenance.ps1 -Repair
```

`-Repair` 会执行 `watchdog.ps1` 并重新启动服务。

## 2. 备份当前配置

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\maintenance.ps1 -Backup
```

会在 `C:\ProgramData\ShutdownGuard\backup-yyyyMMdd-HHmmss.zip` 生成一份包含脚本、exe、注册表策略、日志的备份。

## 3. 升级（换新版本）

推荐直接用新 ZIP 覆盖安装，不需要先卸载：

1. 下载新版本 ZIP 并解压
2. 右键 `install.bat` → 以管理员身份运行
3. `install.ps1` 会停止旧服务、删除旧任务、重新注册，并**保留首次的 `secpol_before.inf`**（不会被覆盖）
4. 安装完自动运行 `verify.ps1`，全部 PASS 即升级成功

## 4. 临时放行关机（例如需要正常重启）

```powershell
New-Item C:\ProgramData\ShutdownGuard\disable.flag -ItemType File -Force
```

服务会放行 1074 拦截和关机 API 拦截；但用户权利策略仍会限制普通账户关机。需要完全恢复正常关机时，使用 `restore.ps1`。

恢复防护：

```powershell
Remove-Item C:\ProgramData\ShutdownGuard\disable.flag -Force
```

## 5. 完全卸载 / 恢复原状

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\restore.ps1
```

会删除服务、两个计划任务、IFEO 拦截，恢复 `SeShutdownPrivilege` 用户权利、电源按钮、`ShutdownFast`、`WaitToKillServiceTimeout`、屏幕保护、NoClose/NoLogOff/NoLockScreen 等设置，并移除 Defender 排除。

## 6. 日志与清理

- 运行日志：`C:\ProgramData\ShutdownGuard\guard.log`
- 心跳日志：`C:\ProgramData\ShutdownGuard\heartbeat.log`
- 维护日志：`C:\ProgramData\ShutdownGuard\maintenance.log`
- 审计记录：`C:\ProgramData\ShutdownGuard\registry-audit.txt`

`maintenance.ps1 -Backup` 会把日志一起打包；日志过大时可手动清理：

```powershell
Remove-Item C:\ProgramData\ShutdownGuard\guard.log -Force
Remove-Item C:\ProgramData\ShutdownGuard\heartbeat.log -Force
```

服务会自动重建日志文件，不影响运行。

## 7. 常见问题

### 服务不在了

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\maintenance.ps1 -Repair
```

`watchdog.ps1` 会尝试 `sc create` 重建服务；如果 `ShutdownGuard.exe` 被删除，请重新运行 `install.bat`。

### `verify.ps1` 报 `ShutdownFast` 不是 0

说明云电脑代理又写回了快速关机开关，运行：

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\watchdog.ps1
```

watchdog 每 5 分钟会自动修正一次。

### 电源按钮又被改回 3

ShutdownGuard 服务每 5 秒检查一次，会自动改回 0；若日志出现 `POWER BUTTON setting was changed by someone`，说明被外部修改过，但已恢复。

### 关机还是发生

先看 `guard.log` 与 `maintenance.log`：

```powershell
Get-Content C:\ProgramData\ShutdownGuard\guard.log -Tail 100
Get-Content C:\ProgramData\ShutdownGuard\heartbeat.log -Tail 20
```

如果 1074 事件的发起进程是 `winlogon.exe` 且 Reason Code 为 `0x500ff`，通常是云平台 ACPI 软关机；本工具已拦截 ACPI 电源键和程序关机 API。如果云平台在宿主机侧直接 hard power off，客户机内部无法拦截，需要在云控制台调整空闲关机策略或使用平台侧旁观者心跳保活。

## 8. 版本与仓库

- 仓库：https://github.com/wocao123456/shutdown-guard
- 最新 Release：`v1.3.0`（以仓库 Releases 页面为准）
- 代码文件与 `README.md` 同目录，`SECOND-CHECK.md` 记录第二次完整性检查结果。
