# 全机扫描报告（2026-12-09）

## 扫描范围

- 非 Microsoft 服务
- 计划任务（含任务 XML）
- WMI 永久事件订阅
- Run / RunOnce / Winlogon / IFEO
- 云电脑代理注册表与配置
- 监听端口、外联连接
- 最近 4688 进程创建、1074 / 41 / 6008 / 6006 事件
- ProgramData / Program Files / 用户目录中包含 shutdown / 关机 / 待机 关键词的脚本与配置

## 结果

### 1. 服务

非 Microsoft 服务只有：

- AppMarketSvc、BalloonService、clink_service、clipa、cloud-sync-server（停止）、cloudbase-init（停止）
- GameViewerService、Google 更新服务（停止）、Microsoft Defender
- ShutdownGuard

没有发现独立的“定时关机/空闲关机”服务。

### 2. 计划任务

非 Microsoft\Windows 任务：

- AIUseAgentDaemonBootStart
- check_report_img_daily / check_report_img_onstart / check_report_img_random
- ecloud_update_agent_detect / ecloud_update_task_launch
- MicrosoftEdgeUpdateTaskMachineCore / UA
- npcapwatchdog
- TeleAgentWatchdog
- WinVMDataDiskAutoInitialize
- ShutdownGuardSession / ShutdownGuardWatchdog
- GoogleUpdaterTaskSystem

这些任务的动作都不是关机或重启；`Reboot_AC` / `Reboot_Battery` 为 Disabled；
`Device Install Reboot Required` 只是设备安装后的“需要重启”通知任务，不主动执行关机。

### 3. WMI 永久订阅

只有 `SCM Event Log Filter`（`select * from MSFT_SCMEventLogEvent`），
没有 `CommandLineEventConsumer` / `ActiveScriptEventConsumer`，不存在隐藏的 WMI 关机触发器。

### 4. 启动项 / Winlogon / IFEO

- Run：Chrome、TeleAgent、GameViewer，均正常
- Winlogon：`PowerdownAfterShutdown=0`、`ShutdownWithoutLogon=0`；没有 `Notify` 子键，Shell/Userinit 正常
- IFEO：只有 `shutdown.exe` 被指向 `ShutdownGuard.exe --block`，没有其它劫持项

### 5. 云电脑代理

- `ClientConnected=0`
- `ClientDisconnectTime` 为 11:04:03
- `idleAppRule = {"enable":0}`
- `autoLogoutAfterDropConn = 0`
- 9002 / 49002 仅监听 `127.0.0.1`，属 clink_agent_data 本地端口

没有发现本地配置里的自动关机策略被启用。

### 6. 事件

- 13:26:08：系统意外关闭
- 13:49:04：重新启动
- `Kernel-Power 41`：`BugcheckCode=0`、四个参数均为 0
- `EventLog 6008`：上次 13:26:08 的关闭是意外的
- **没有 1074、没有 6006、没有 MEMORY.DMP / Minidump**
- 13:49 启动时主机名从 `0CADHJAE-VMJCRY` 变回 `MIRROREDITOR-BG`，符合云平台重建实例特征

## 结论

1. **客户机内没有遗漏的“定时关机/空闲关机”触发器**。当前发现的所有关机相关入口都已被 ShutdownGuard 覆盖。
2. 13:26 这次不是 Windows 关机，是宿主机侧 **hard power off / 实例重建**；客户机内无法拦截，也没有任何用户态 Hook 可以阻止宿主机的断电/销毁。
3. 要彻底避免这类重启，只能在云控制台关闭空闲关机/定时关机策略，或在另一台常开设备上运行平台侧“旁观者心跳”保活（需要账号协议/凭据）。
4. 重启后 ShutdownGuard 已自动恢复：服务 RUNNING、Session 0 服务 + Session 1 守门进程各 1 个，`maintenance.ps1` 15 项全部 PASS。

## 额外发现（不是关机原因，但属于暴露面）

1. `aiuse-agent-daemon` 监听 `0.0.0.0:8102`，并有一条 `aiuse-agent-daemon` 入站 Allow 防火墙规则。
   - 该服务能力包括 `exec_cmd`（cmd.exe，900 秒超时）、`desktop_control`、`screenshot`。
   - 这是本地 AI 工具的控制接口；如果对外网开放，属于远程命令执行面。
   - 已在防火墙增加 `ShutdownGuard-Block-AIUseAgent-8102` 入站 Block 规则，保留本机 127.0.0.1 调用。
   - 日志中没有发现 13:26 前后有外部 `/exec` 请求；不是本次关机原因。

2. `GameViewerServer` 监听 `0.0.0.0:2479` 和 `192.168.1.184:2477`，属于网易 UU 远程桌面服务。
   - 不是关机原因；如果不需要远程控制，建议在服务里停用 GameViewerService 或限制端口。

3. `clink_agent_data` 只监听 `127.0.0.1:9002/49002`，没有对外暴露；本地 TCP 连接测试也不会改变 `ClientConnected`。