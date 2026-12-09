# ShutdownGuard

Windows / 天翼云电脑防待机自动关机工具。包含：

- ACPI 电源键改为“不操作”并每 5 秒防篡改
- 监听 Event ID 1074，调用 AbortSystemShutdown
- 对 ExitWindowsEx / InitiateSystemShutdownEx / NtShutdownSystem / NtSetSystemPowerState / WTSLogoffSession 做 IAT Hook
- 移除活动进程的 SeShutdownPrivilege，并通过 secedit 收紧用户权利
- 会话守门窗口拦截 WM_QUERYENDSESSION
- PowerCreateRequest + SetThreadExecutionState + 鼠标微动 keep-alive
- IFEO 拦截 shutdown.exe
- 屏幕保护 / 锁屏 / 会话空闲断连全部关闭
- ShutdownFast 快速关机关闭，服务/应用关机等待时间加长
- 服务 + 双计划任务 + watchdog 自恢复

## 快速安装

1. 把整个仓库下载/解压到 Windows。
2. 右键 `install.bat`，以管理员身份运行（或管理员 PowerShell 执行 `install.ps1`）。
3. 安装完成后检查：

```powershell
sc query ShutdownGuard
Get-Process ShutdownGuard
Get-Content C:\ProgramData\ShutdownGuard\status.json
Get-Content C:\ProgramData\ShutdownGuard\guard.log -Tail 50
```

## 临时放行 / 恢复

```powershell
# 临时允许关机（服务放行，但仍受用户权利策略限制）
New-Item C:\ProgramData\ShutdownGuard\disable.flag -ItemType File -Force

# 彻底恢复
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\restore.ps1
```

## 文件说明

| 文件 | 用途 |
|---|---|
| `ShutdownGuard.cs` / `.exe` | 主程序：服务 + 会话守门 + 拦截模式 |
| `install.ps1` / `install.bat` | 一键安装 |
| `restore.ps1` | 一键恢复（删服务、任务、IFEO、恢复用户权利） |
| `watchdog.ps1` | 每 5 分钟自检/恢复/心跳 |
| `ShutdownTest.cs` / `.exe` | 关机 API 自测工具（不真正关机时返回错误码） |
| `registry-audit.txt` | 本机注册表深挖记录 |
| `shutdown-fix-report.md` | 完整诊断报告 |

> 说明：如果云平台在宿主机侧直接 hard power off，客户机内部无法阻止；本工具覆盖 ACPI 软关机、程序关机 API、shutdown.exe、WTS 注销、屏幕保护/锁屏和会话空闲断连。

---
ShutdownGuard —— 天翼云电脑“待机/空闲自动关机”防护
======================================================

一、问题定位（2026-12-09）
1. 本机是 OpenStack 上的天翼云电脑（Windows Server 2022，cloudbase-init + ctyun clink 云电脑代理）。
2. powercfg /a 显示本机不支持 S1/S2/S3 待机与休眠，所以“待机”不是 Windows 睡眠。
3. 系统日志里每次关机都是：
   winlogon.exe 代表 NT AUTHORITY\SYSTEM 发起“关闭电源”，Reason Code 0x500ff。
   这是典型的 ACPI 电源键 / 云平台软关机路径，不是计划任务、不是 Windows Update。
4. 电源按钮动作原本是 3 = 关机（HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\...\7648efa3...\ACSettingIndex）。
5. 天翼云电脑代理 clink_agent_data.exe 内含 CIdleAppRule（空闲应用规则）、ExitWindowsEx、WTSLogoffSession、GetLastInputInfo，
   说明它具备“空闲判定→注销/关机”的能力；其服务端策略当前为 idleAppRule {"enable":0}，
   但策略可由云端随时下发。TeleAgent 聊天时保持不关机，说明该判定与“用户输入/系统电源请求”有关。

二、已做的防护（多层，互为备份）
1. ACPI 电源键：把“电源按钮动作”改为 0 = 不采取任何操作（AC/DC 都改），
   并将所有电源方案的该值写 0；同时关闭休眠、快速启动、待机/休眠/显示器/磁盘超时。
2. ShutdownGuard 系统服务（自动启动、SYSTEM、失败自动重启）：
   - 监听 System 日志 Event ID 1074（任何进程发起关机），立即调用 AbortSystemShutdown 回滚；
   - 监听进程创建：发现 shutdown.exe 立即结束；
   - 每 10 秒对活动会话的所有进程做 IAT Hook：
     user32!ExitWindowsEx、advapi32!InitiateSystemShutdownExW/A、InitiateShutdownW/A、
     ntdll!NtShutdownSystem、NtSetSystemPowerState、wtsapi32!WTSLogoffSession/WTSDisconnectSession
     全部改为直接返回失败/拒绝，程序调用关机 API 无效；
   - 对活动会话进程移除 SeShutdownPrivilege（并配合本机用户权利策略把该特权从 Everyone/Administrators/Backup Operators 移除），
     这样即使程序绕过 IAT Hook，也会因没有“关闭系统”特权而失败（错误 1314/5）；
   - 每 30 秒重新写一次电源按钮=0、待机/休眠/显示器/磁盘超时=0，防止被云电脑代理改回。
3. ShutdownGuard 会话守门进程（每个交互会话一个，登录计划任务 + 服务自动拉起）：
   - 创建隐藏顶层窗口，处理 WM_QUERYENDSESSION 时返回 FALSE 并调用 ShutdownBlockReasonCreate；
   - 持有 PowerCreateRequest（SystemRequired + DisplayRequired）和 SetThreadExecutionState，
     在 powercfg /requests 中可见，防止系统空闲判定；
   - 每 5 秒检查 GetLastInputInfo，空闲超过 15 秒就做一次 1 像素鼠标微动（并还原），
     让云电脑代理的“无操作/空闲”判定始终认为有人在操作。这是专门针对“TeleAgent 聊天时不关机”的现象做的保活。
4. shutdown.exe 拦截：
   - 通过 Image File Execution Options（IFEO）把 shutdown.exe 的 Debugger 指向 ShutdownGuard.exe --block，
     任何程序执行 shutdown /s /r /l 都会被截获并记录，不会真正执行；
   - 同时 WMI 进程监听会杀掉任何仍被启动的 shutdown.exe。
5. 关闭 Windows Update 自动重启相关项（本机原本 NoAutoUpdate=1，Reboot_AC/Reboot_Battery 已禁用），服务启动时也会再次确认。

三、验收方法
1. 服务状态：
   sc query ShutdownGuard
   Get-Process ShutdownGuard
2. 实时状态文件：
   C:\ProgramData\ShutdownGuard\status.json
3. 日志：
   C:\ProgramData\ShutdownGuard\guard.log
4. 电源按钮设置：
   reg query "HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\381b4222-f694-41f0-9685-ff5bb260df2e\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280"
   期望 ACSettingIndex=0x0、DCSettingIndex=0x0
5. 电源请求：
   powercfg /requests
   期望看到 ShutdownGuard keep-alive: prevent cloud desktop idle shutdown
6. 关机拦截自测（不会真关机）：
   C:\ProgramData\ShutdownGuard\shutdown.real.exe /s /t 30   -> 应返回 Access is denied.(5)
   C:\ProgramData\ShutdownGuard\ShutdownTest.exe --exit      -> 应返回 ExitWindowsEx=False err=1314
   C:\ProgramData\ShutdownGuard\ShutdownTest.exe --init 30   -> 应返回 InitiateSystemShutdownEx=False err=5

四、如需临时关闭防护（例如要正常关机/重启）
   在 C:\ProgramData\ShutdownGuard\ 下新建空文件 disable.flag
   然后手动执行 C:\ProgramData\ShutdownGuard\shutdown.real.exe /s /t 0
   （IFEO 只拦 shutdown.exe，不拦改名的 shutdown.real.exe；但用户权利策略已移除 SeShutdownPrivilege，
     仍可能需要用 restore.ps1 恢复策略后才能关机。）
   彻底恢复：以管理员运行 C:\ProgramData\ShutdownGuard\restore.ps1

五、文件清单
   ShutdownGuard.cs / ShutdownGuard.exe   主程序（服务 + 会话守门 + 拦截模式）
   ShutdownTest.cs / ShutdownTest.exe     只用于自测关机 API，可删除
   shutdown.real.exe                      shutdown.exe 的原样备份
   guard.log                              运行日志
   status.json                            实时状态
   secpol_before.inf                      修改前的用户权利策略备份
   restore.ps1                            一键恢复脚本

六、2026-12-09 11:3x 追加加固
1. SeShutdownPrivilege 的进程级移除已扩展到所有非关键进程（含 svchost；不含 system/smss/csrss/wininit/services/lsass/winlogon 等核心进程），
   新进程创建后 300ms 内也会被移除，防止服务级/后台程序绕过。
2. ShutdownGuardSession 会话守门进程增加单实例检查：同会话已有守门进程时，新启动的进程立即退出，不会重复。
3. 计划任务调整：
   - ShutdownGuardSession：仅登录时启动会话守门（--session），不再每 5 分钟重复拉起；
   - ShutdownGuardWatchdog：登录时 + 每 5 分钟检查并恢复服务、守门进程、屏幕保护、电源按钮、待机超时，并刷新 status.json。
4. 屏幕保护/锁屏：ScreenSaveActive=0、ScreenSaveTimeOut=0、InactivityTimeoutSecs=0、NoLockScreen=1，由 watchdog 每 5 分钟重写。
5. Defender 已排除 C:\ProgramData\ShutdownGuard 目录。
6. 交流/直流 待机、休眠、显示器、磁盘超时全部为 0（DC 也设为 0）。

七、2026-12-09 11:4x 最终加固（万全准备）
1. 电源按钮防篡改：服务每 5 秒检查一次所有电源方案的 PBUTTONACTION，发现被改回 3（关机）会立刻改回 0 并写日志。
2. 屏幕保护/锁屏彻底关闭：ScreenSaveActive=0、ScreenSaveTimeOut=0、InactivityTimeoutSecs=0、NoLockScreen=1；NoClose=1 隐藏开始菜单关机入口（watchdog 每 5 分钟重写）。
3. 网络/总线省电关闭：PCIe ASPM=0、USB 选择性暂停=0；VirtIO 网卡不支持“允许计算机关闭此设备”，无需设置。
4. 过程审计：已开启 Process Creation 成功/失败审计并记录命令行（4688），可用于追溯是谁发起了关机。
5. 会话守门 keep-alive 频率调至每 2 秒检查、空闲 ≥8 秒即微动鼠标（实际 idle 日志稳定在 8 秒内），进一步压制云电脑空闲判定。
6. 进程权限剥夺延迟从 300ms 降到 50ms，新进程几乎来不及调用关机 API。
7. 心跳日志 C:\ProgramData\ShutdownGuard\heartbeat.log：每 5 分钟记录 boot、idle、服务状态、守门进程数，便于早上验收整夜是否稳定。
8. 服务删除/停用也能由 ShutdownGuardWatchdog 自动 sc create / sc config start= auto / Start-Service 恢复。
9. 远程关机特权 SeRemoteShutdownPrivilege 在策略中置空（本地令牌为旧登录令牌，重启后彻底生效）。
10. Defender 排除目录 C:\ProgramData\ShutdownGuard。
八、注册表深挖结果（2026-12-09 11:5x）
1. HKLM\SOFTWARE\ecloudsoft\Mirror\Cloudbase\ShutdownFast 原值 = 1：
   这是天翼云电脑的“快速关机”开关，开启后会把 HKCU\Control Panel\Desktop 的 AutoEndTasks 设为 1、
   WaitToKillAppTimeout 设为 5000，导致关机几乎瞬间完成，第三方来不及拦截。
   已改为 0，并把 AutoEndTasks=0、WaitToKillAppTimeout=20000、HungAppTimeout=20000。
2. HKLM\SYSTEM\CurrentControlSet\Control\WaitToKillServiceTimeout 原值 = 5000，已改为 60000，
   给服务/守门程序留出更长的反应时间。
3. HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\29F6C1DB...（睡眠超时策略）和
   9D7815A6...（休眠超时策略）原为空，已写入 ACSettingIndex=0、DCSettingIndex=0，防止策略层强制睡眠/休眠。
4. HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoClose=1（原本已存在），
   新增 HKCU 的 NoClose=1、NoLogOff=1，隐藏开始菜单的关机/注销入口。
5. HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp 与 Console 的
   MaxIdleTime / MaxDisconnectionTime / MaxLoginTime 已全部设为 0，避免 RDP/会话空闲断连。
6. Winlogon：PowerdownAfterShutdown=0（关机后不电源切断），ShutdownWithoutLogon=0；
   ShutdownFlags=43 为 Winlogon 内部状态值，未改动（避免破坏登录/注销流程）。
7. 其它深挖但判定无关的项（供参考）：
   - WAN Miniport (PPTP) 的 InactivityIdleSeconds=60：只影响 VPN 拨号，不是物理网卡；
   - ClipSVC\Parameters\InactivityShutdownDelay=300、SoftwareProtectionPlatform\InactivityShutdownDelay=30：
     是服务自身空闲退出，不是整机关机；
   - HKLM\SYSTEM\CurrentControlSet\Control\Power\MSDisabled=1、HibernateEnabled=0、HiberbootEnabled=0：
     已是禁用睡眠/休眠/快速启动的状态；
   - HKU\...\Explorer\Shutdown\CleanShutdown=0：只是上次关机未清理标记。
8. 注册表审计完整输出：C:\ProgramData\ShutdownGuard\registry-audit.txt
## 安装后自检

运行：

```powershell
powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\verify.ps1
```

逐项检查：服务、守门进程、电源按钮=0、ShutdownFast=0、WaitToKillServiceTimeout=60000、shutdown.exe IFEO、powercfg 电源请求、计划任务、NoClose、NoLockScreen。全部显示 `PASS` 即安装完成。

## 安装/恢复脚本使用方法

- 安装：解压后右键 `install.bat` → 以管理员身份运行；或管理员 PowerShell：
  `powershell -ExecutionPolicy Bypass -File .\install.ps1`
- 验证：`powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\verify.ps1`
- 恢复：`powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\restore.ps1`
## 后续维护

- 日常巡检：`powershell -ExecutionPolicy Bypass -File C:\ProgramData\ShutdownGuard\maintenance.ps1`
- 巡检并自动修复：同上加 `-Repair`
- 备份当前配置：同上加 `-Backup`
- 完整维护手册见仓库根目录 `MAINTENANCE.md`
- 第二次完整性检查记录见 `SECOND-CHECK.md`
## 事件记录

- 2026-12-09 13:26 意外断电 / 13:49 重启：日志只有 Kernel-Power 41（BugcheckCode=0）和 6008，没有 1074/6006，无 dump。属于宿主机侧 hard power off，客户机无法拦截。详见 `INCIDENT-2026-12-09-1349.md`。
## 全机扫描记录

- 2026-12-09 全机扫描：未发现遗漏的本地关机触发器；13:26 为宿主机 hard power off / 实例重建，客户机无法拦截。
- 详见 `GLOBAL-SCAN-2026-12-09.md`。
## 暴露面提醒

- `aiuse-agent-daemon` 默认监听 `0.0.0.0:8102`（含 exec_cmd 能力），已增加防火墙 Block 规则 `ShutdownGuard-Block-AIUseAgent-8102`，仅保留本机 127.0.0.1 可用。
- `GameViewerServer` 监听 `0.0.0.0:2479`，如不使用网易 UU 远程可停用该服务。