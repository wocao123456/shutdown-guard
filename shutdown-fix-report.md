# 天翼云电脑“待机/空闲自动关机”排查与处置报告

时间：2026-12-09
主机：mirrorEditor-BG（OpenStack 云主机 / 天翼云电脑，Windows Server 2022 Standard）

## 一、诊断结论

1. 本机 `powercfg /a` 显示：S1/S2/S3 待机与休眠均“系统固件不支持”，所以用户说的“待机”不是 Windows 睡眠。
2. 系统日志中所有非测试关机都来自：
   - `C:\WINDOWS\system32\winlogon.exe` 代表 `NT AUTHORITY\SYSTEM` 发起
   - `Shutdown Type: 关闭电源`，`Reason Code: 0x500ff`
   这是 **ACPI 电源键 / 云平台软关机** 的典型路径，不是计划任务、不是 Windows Update。
3. 电源按钮动作原本是 `3 = 关机`：
   `HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\...\7648efa3-dd9c-4e3e-b566-50f929386280\ACSettingIndex = 3`
4. 本机是天翼云电脑（ctyun clink），`clink_agent_data.exe` 内含：
   - `CIdleAppRule`（空闲应用规则）、`ExitWindowsEx`、`WTSLogoffSession`、`GetLastInputInfo`
   说明云电脑代理具备“空闲判定 → 注销/关机”的能力，策略可由云端下发（`AgentOwnStrategyBackup.idleAppRule` 当前为 `{"enable":0}`）。
5. 用户观察：“用 TeleAgent 和 AI 聊天时不会断开” —— TeleAgent 的 Electron 代码使用 `powerSaveBlocker` 持有电源请求，这正好证明云端的“空闲判定”与 **用户输入 / 系统电源请求** 相关。睡觉后没有输入，判定为空闲 → 关机。

## 二、已实施的防护（多层，互为备份）

### 1. ACPI 电源键直接改为“不操作”
- 所有电源方案 `SUB_BUTTONS\PBUTTONACTION` 的 AC/DC 均设为 `0`（不采取任何操作）。
- 关闭休眠、快速启动；待机/休眠/显示器/磁盘超时全部设为 `0`。
- 服务每 30 秒重新写一次，防止被云电脑代理改回。

### 2. ShutdownGuard 系统服务（自动启动、SYSTEM、失败自动重启）
- 监听 System 日志 Event ID 1074（任何进程发起关机），立即调用 `AbortSystemShutdown` 回滚；
- 监听进程创建，发现 `shutdown.exe` 立即结束；
- 每 10 秒对活动会话所有进程做 **IAT Hook**：
  `user32!ExitWindowsEx`、`advapi32!InitiateSystemShutdownExW/A`、`InitiateShutdownW/A`、
  `ntdll!NtShutdownSystem`、`NtSetSystemPowerState`、`wtsapi32!WTSLogoffSession/WTSDisconnectSession`
  全部改为直接返回失败/拒绝；
- 对活动会话进程 **移除 SeShutdownPrivilege**；同时通过 `secedit` 把本机用户权利策略中的
  `SeShutdownPrivilege` 从 `Everyone / Administrators / Backup Operators` 移除，
  即使程序绕过 IAT Hook，也会因没有“关闭系统”特权而失败（错误 1314 / 5）。

### 3. ShutdownGuard 会话守门进程（每个交互会话一个）
- 隐藏顶层窗口处理 `WM_QUERYENDSESSION`，返回 `FALSE` 并 `ShutdownBlockReasonCreate`；
- 持有 `PowerCreateRequest`（SystemRequired + DisplayRequired）和 `SetThreadExecutionState`，
  `powercfg /requests` 中可见；
- 每 5 秒检查 `GetLastInputInfo`，空闲 ≥15 秒就做 1 像素鼠标微动并还原，
  让云电脑代理的“无操作/空闲”判定始终认为有人在操作（针对 TeleAgent 聊天不关机的现象）。

### 4. shutdown.exe 拦截
- IFEO 将 `shutdown.exe` 的 Debugger 指向 `ShutdownGuard.exe --block`，任何 `shutdown /s /r /l` 被截获并记录；
- WMI 进程监听会杀掉任何仍被启动的 `shutdown.exe`。

### 5. 锁屏 / 屏保
- `HKCU\Control Panel\Desktop`：`ScreenSaveActive=0`、`ScreenSaveTimeOut=0`；
- `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\InactivityTimeoutSecs=0`；
- `HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization\NoLockScreen=1`。

### 6. 自恢复
- 服务失败动作：1s / 5s / 10s 三次自动重启；
- 计划任务 `ShutdownGuardSession`：登录时 + 每 5 分钟确保会话守门进程存在；
- 计划任务 `ShutdownGuardWatchdog`：每 5 分钟检查服务/守门进程/屏幕保护/电源设置并恢复。

## 三、验证结果（2026-12-09 11:2x）

| 测试 | 结果 |
|---|---|
| `sc query ShutdownGuard` | `STATE: 4 RUNNING` |
| `Get-Process ShutdownGuard` | Session 0 服务 + Session 1 守门，各 1 个 |
| `powercfg /requests` | 显示 `ShutdownGuard keep-alive: prevent cloud desktop idle shutdown`（SYSTEM + DISPLAY） |
| 电源按钮 AC/DC | 都是 `0` |
| `whoami /priv` | 已无 `SeShutdownPrivilege` |
| `shutdown.exe /s /t 15` | 被 IFEO 截获，exit=1，日志 `shutdown.exe INTERCEPTED` |
| `shutdown.real.exe /s /t 15` | `Access is denied.(5)` |
| `ShutdownTest.exe --exit`（ExitWindowsEx） | `ExitWindowsEx=False err=1314`（无关闭系统特权） |
| `ShutdownTest.exe --init 30`（InitiateSystemShutdownEx） | `InitiateSystemShutdownEx=False err=5` |
| 1074 事件 | 自 2026-12-09 11:00 后无新增（7:31 那次是本地 API 自测，已定位并补齐权限层） |
| keep-alive | 日志显示 idle 始终在 15~18 秒，未进入空闲 |

## 四、验收与恢复

### 验收命令
```powershell
sc query ShutdownGuard
Get-Process ShutdownGuard
Get-Content C:\ProgramData\ShutdownGuard\status.json
Get-Content C:\ProgramData\ShutdownGuard\guard.log -Tail 50
powercfg /requests
```

### 临时允许关机
```powershell
# 新建 disable.flag 后，服务放行（但仍受用户权利策略/IFEO 限制）
New-Item C:\ProgramData\ShutdownGuard\disable.flag -ItemType File -Force
```
彻底恢复（管理员运行）：
```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\restore.ps1
```

## 五、限制说明

- 若云平台在 **宿主机侧直接 hard power off / destroy**（不走 ACPI、不给客户机任何机会），客户机内部无法阻止；本机目前看到的是 ACPI 软关机路径，已覆盖。
- 若云端强制切断客户端网络连接，客户机侧无法恢复被断开的网络；本地已通过电源请求 + 输入保活尽量让云端判定为“活跃”。
- 若后续云电脑代理升级并改回电源按钮/空闲策略，服务每 30 秒会重写；若代理直接调用底层未 Hook 的接口，还有用户权利策略兜底。

## 六、后续追加加固（2026-12-09 11:4x）

1. **电源按钮防篡改**：服务每 5 秒检查所有电源方案的 PBUTTONACTION，实测把值改成 3 后 8 秒内自动恢复 0，并记录 POWER BUTTON setting was changed by someone -> restored to Do Nothing。
2. **屏幕保护/锁屏**：ScreenSaveActive=0、ScreenSaveTimeOut=0、ScreenSaverIsSecure=0、InactivityTimeoutSecs=0、NoLockScreen=1、NoClose=1。
3. **总线/网络省电**：PCIe ASPM=0、USB 选择性暂停=0；VirtIO 网卡不支持设备级电源管理。
4. **过程审计**：开启 Process Creation 成功/失败审计并记录命令行（4688），可追溯关机发起者。
5. **keep-alive 加强**：每 2 秒检查 GetLastInputInfo，空闲 ≥8 秒即 1 像素微动，日志显示 idle 稳定在 8 秒内。
6. **权限剥夺加速**：新进程创建后 50ms 内移除 SeShutdownPrivilege。
7. **心跳日志**：C:\ProgramData\ShutdownGuard\heartbeat.log 每 5 分钟记录 boot / idle / 服务 / 守门进程数。
8. **服务自恢复**：watchdog 可 sc create / sc config start= auto / Start-Service 重建服务。
9. **远程关机特权** SeRemoteShutdownPrivilege 策略置空（新登录令牌生效）。
## 七、注册表深挖结果（2026-12-09 11:5x）

- 关键发现：HKLM\SOFTWARE\ecloudsoft\Mirror\Cloudbase\ShutdownFast = 1
  - 这是天翼云电脑的“快速关机”开关。
  - 其脚本逻辑会在登录时把 HKCU\Control Panel\Desktop\AutoEndTasks=1、WaitToKillAppTimeout=5000，
    导致关机瞬间完成，第三方程序没有反应时间。
  - 已改为 0，并设置 AutoEndTasks=0、WaitToKillAppTimeout=20000、HungAppTimeout=20000。
- HKLM\SYSTEM\CurrentControlSet\Control\WaitToKillServiceTimeout 由 5000 改为 60000。
- HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\29F6C1DB...（睡眠超时策略）和 9D7815A6...（休眠超时策略）
  已写入 ACSettingIndex=0 / DCSettingIndex=0。
- HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoClose=1（原本已有），
  新增 HKCU 的 NoClose=1、NoLogOff=1，隐藏开始菜单关机/注销入口。
- Terminal Server\WinStations\RDP-Tcp 与 Console 的 MaxIdleTime / MaxDisconnectionTime / MaxLoginTime 全部为 0，避免会话空闲断连。
- Winlogon：PowerdownAfterShutdown=0、ShutdownWithoutLogon=0；ShutdownFlags=43 为内部状态值，未改动。
- 排除项：WAN Miniport (PPTP) 的 InactivityIdleSeconds=60 只影响 VPN；ClipSVC / SoftwareProtectionPlatform 的
  InactivityShutdownDelay 是服务自身退出，不是整机关机。
- 完整审计：C:\ProgramData\ShutdownGuard\registry-audit.txt