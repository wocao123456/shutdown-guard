# ShutdownGuard 一键恢复脚本（以管理员身份运行）
$ErrorActionPreference = 'SilentlyContinue'
$dir = 'C:\ProgramData\ShutdownGuard'

Write-Host '[1/7] 停止并删除 ShutdownGuard 服务...'
sc.exe stop ShutdownGuard | Out-Null
Start-Sleep -Seconds 2
sc.exe delete ShutdownGuard | Out-Null
Get-Process ShutdownGuard -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host '[2/7] 删除计划任务...'
Unregister-ScheduledTask -TaskName 'ShutdownGuardSession' -Confirm:$false -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName 'ShutdownGuardWatchdog' -Confirm:$false -ErrorAction SilentlyContinue

Write-Host '[3/7] 移除 shutdown.exe 的 IFEO 拦截...'
Remove-Item 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\shutdown.exe' -Recurse -Force -ErrorAction SilentlyContinue

Write-Host '[4/7] 恢复 SeShutdownPrivilege / SeRemoteShutdownPrivilege 用户权利...'
if (Test-Path "$dir\secpol_before.inf") {
    cmd.exe /c "echo y| secedit /configure /db `"$dir\restore.sdb`" /cfg `"$dir\secpol_before.inf`" /areas USER_RIGHTS /overwrite" | Out-Null
    Write-Host '    已恢复为修改前的用户权利策略。'
} else {
    Write-Host '    未找到 secpol_before.inf，跳过；可手动在 secpol.msc 中把“关闭系统”加回 Administrators。'
}

Write-Host '[5/7] 恢复电源按钮、睡眠/休眠/显示器/磁盘超时...'
powercfg /setacvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 3
powercfg /setdcvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 3
powercfg /setactive SCHEME_CURRENT
powercfg /change standby-timeout-ac 15
powercfg /change monitor-timeout-ac 10
powercfg /change disk-timeout-ac 20
Remove-Item 'HKLM:\SOFTWARE\Policies\Microsoft\Power\PowerSettings\29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA' -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item 'HKLM:\SOFTWARE\Policies\Microsoft\Power\PowerSettings\9D7815A6-7EE4-497E-8888-515A05F02364' -Recurse -Force -ErrorAction SilentlyContinue

Write-Host '[6/7] 恢复快速关机 / 关机等待时间 / 开始菜单策略...'
reg add "HKLM\SOFTWARE\ecloudsoft\Mirror\Cloudbase" /v ShutdownFast /t REG_DWORD /d 1 /f | Out-Null
reg add "HKLM\SYSTEM\CurrentControlSet\Control" /v WaitToKillServiceTimeout /t REG_SZ /d 5000 /f | Out-Null
reg add "HKCU\Control Panel\Desktop" /v AutoEndTasks /t REG_SZ /d 0 /f | Out-Null
reg add "HKCU\Control Panel\Desktop" /v WaitToKillAppTimeout /t REG_SZ /d 20000 /f | Out-Null
reg add "HKCU\Control Panel\Desktop" /v HungAppTimeout /t REG_SZ /d 5000 /f | Out-Null
reg add "HKCU\Control Panel\Desktop" /v ScreenSaveActive /t REG_SZ /d 1 /f | Out-Null
reg add "HKCU\Control Panel\Desktop" /v ScreenSaveTimeOut /t REG_SZ /d 600 /f | Out-Null
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoClose /f | Out-Null
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoLogOff /f | Out-Null
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoClose /f | Out-Null
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoLogOff /f | Out-Null
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" /v InactivityTimeoutSecs /f | Out-Null
reg delete "HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization" /v NoLockScreen /f | Out-Null

Remove-NetFirewallRule -DisplayName "ShutdownGuard-Block-AIUseAgent-8102" -ErrorAction SilentlyContinue
Write-Host '[7/7] 移除 Defender 排除并清理开关文件...'
Remove-MpPreference -ExclusionPath $dir -ErrorAction SilentlyContinue
Remove-MpPreference -ExclusionProcess 'ShutdownGuard.exe' -ErrorAction SilentlyContinue
Remove-Item "$dir\disable.flag" -Force -ErrorAction SilentlyContinue
Remove-Item "$dir\allow-shutdown.flag" -Force -ErrorAction SilentlyContinue
Write-Host '完成。防护文件仍保留在 C:\ProgramData\ShutdownGuard，可手动删除。'
