# ShutdownGuard 第二次完整性检查（2026-12-09）

## 一、检查范围

- 本地 `C:\ProgramData\ShutdownGuard` 与 GitHub 仓库 `wocao123456/shutdown-guard`
- 安装包内全部脚本、exe、说明、审计文件
- 新机器从零安装的完整链路：`install.bat` → `install.ps1` → `verify.ps1`
- 恢复链路：`restore.ps1`
- 日常维护链路：`maintenance.ps1` / `watchdog.ps1`

## 二、检查结果

| 检查项 | 结果 | 说明 |
|---|---|---|
| 仓库文件数量 | PASS | 主文件 17 个（含本次新增 maintenance / MAINTENANCE / SECOND-CHECK / INCIDENT / GLOBAL-SCAN） |
| 远端 blob SHA 与本地一致 | PASS | 全部逐文件比对 |
| Release ZIP 下载 SHA-256 一致 | PASS | v1.2.0 已验证；v1.3.0 本次重新生成 |
| 源码 + 编译好的 exe 均已上传 | PASS | `ShutdownGuard.cs` + `ShutdownGuard.exe` |
| 新机器可无 csc 安装 | PASS | `install.ps1` 优先编译，失败则使用包内 exe |
| 安装脚本自动提权 | PASS | `install.bat` 使用 `RunAs` |
| 安装脚本复制全部运行文件 | PASS | 本次补入 maintenance / MAINTENANCE / SECOND-CHECK / install.ps1 |
| 安装脚本保留原始策略备份 | PASS | 已修复重复安装覆盖 `secpol_before.inf` 的问题 |
| 安装后自动自检 | PASS | `install.ps1` 末尾调用 `verify.ps1`，本机 10 项全 PASS |
| 恢复脚本清理完整 | PASS | 本次补入 Wow6432Node 的 NoClose/NoLogOff/InactivityTimeoutSecs 清理 |
| 日常维护脚本 | PASS | 新增 `maintenance.ps1`，支持 `-Repair`、`-Backup` |
| 维护文档 | PASS | 新增 `MAINTENANCE.md` |
| 开机自恢复链路 | PASS | 服务自启 + `ShutdownGuardSession` + `ShutdownGuardWatchdog`（5 分钟） |
| 1074 事件回滚链路 | PASS | 服务监听 + `AbortSystemShutdown` |
| API Hook 链路 | PASS | winlogon/explorer/clink_agent_data/GameViewer 等 IAT Hook 日志已验证 |
| 注册表深挖设置持久化 | PASS | `ShutdownFast=0`、`WaitToKillServiceTimeout=60000`、电源策略 0 等已写入 watchdog |

## 三、本次补掉的遗漏

1. `restore.ps1` 未清理 `HKLM\SOFTWARE\Wow6432Node\...\Policies\Explorer` 的 `NoClose/NoLogOff`，以及 Wow6432Node 的 `InactivityTimeoutSecs` —— 已补。
2. `install.ps1` 未复制 `maintenance.ps1`、`MAINTENANCE.md`、`SECOND-CHECK.md`、`install.ps1` 自身到 ProgramData —— 已补。
3. `verify.ps1` 只检查 10 项，缺少 `SeShutdownPrivilege` 策略、心跳年龄、1074 事件等 —— `maintenance.ps1` 已覆盖 13 项，可与 `verify.ps1` 配合。
4. 没有日常维护入口和升级/回滚说明 —— 新增 `maintenance.ps1`、`MAINTENANCE.md`。
5. 旧版 `README.md` 没有说明 `verify.ps1` / `maintenance.ps1` 的用法 —— 本次更新 README 的“安装后自检 / 维护”章节。

## 四、结论

第二次检查未发现阻断新机器安装的缺件。新增维护脚本和文档后，仓库形成完整闭环：

安装 → 自检 → 日常巡检 → 自动修复 → 升级 → 恢复。

## 五、2026-12-09 13:26 意外断电记录

- Kernel-Power 41（BugcheckCode=0）、EventLog 6008，无 1074/6006、无 dump。
- 判定为宿主机侧 hard power off / 实例重建，客户机内无法拦截。
- 详见 `INCIDENT-2026-12-09-1349.md`；重启后维护检查 15 项全 PASS。