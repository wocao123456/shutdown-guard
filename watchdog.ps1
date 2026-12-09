# ShutdownGuard watchdog: 保持服务/会话守门/关键电源设置存活
$ErrorActionPreference = 'SilentlyContinue'
$dir = 'C:\ProgramData\ShutdownGuard'
if (Test-Path "$dir\disable.flag") { exit 0 }

# 1. 服务
$svc = Get-Service -Name 'ShutdownGuard' -ErrorAction SilentlyContinue
if (-not $svc) {
    sc.exe create ShutdownGuard binPath= "C:\ProgramData\ShutdownGuard\ShutdownGuard.exe --service" start= auto obj= LocalSystem DisplayName= "ShutdownGuard Anti-Shutdown Guard" | Out-Null
    sc.exe failure ShutdownGuard reset= 0 actions= restart/1000/restart/5000/restart/10000 | Out-Null
    Start-Sleep -Seconds 1
    $svc = Get-Service -Name 'ShutdownGuard' -ErrorAction SilentlyContinue
}
if ($svc) {
    sc.exe config ShutdownGuard start= auto | Out-Null
    if ($svc.Status -ne 'Running') { Start-Service -Name 'ShutdownGuard' }
}

# 2. 会话守门进程（任意非 0 会话）
$sessionGuard = Get-Process -Name 'ShutdownGuard' -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -ne 0 }
if (-not $sessionGuard) {
    $task = Get-ScheduledTask -TaskName 'ShutdownGuardSession'
    if ($task -and $task.State -eq 'Disabled') { Enable-ScheduledTask -TaskName 'ShutdownGuardSession' | Out-Null }
    schtasks.exe /run /tn 'ShutdownGuardSession' | Out-Null
}

# 3. 屏幕保护 / 锁屏 / 电源按钮 / 待机超时
New-Item -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer' -Force | Out-Null
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer' -Name 'NoClose' -Value 1 -Type DWord
New-Item -Path 'HKCU:\Control Panel\Desktop' -Force | Out-Null
Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name 'ScreenSaveActive' -Value '0' -Type String
Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name 'ScreenSaveTimeOut' -Value '0' -Type String
Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop' -Name 'ScreenSaverIsSecure' -Value '0' -Type String
reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" /v InactivityTimeoutSecs /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization" /v NoLockScreen /t REG_DWORD /d 1 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\ecloudsoft\Mirror\Cloudbase" /v ShutdownFast /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA" /v ACSettingIndex /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA" /v DCSettingIndex /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\9D7815A6-7EE4-497E-8888-515A05F02364" /v ACSettingIndex /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Policies\Microsoft\Power\PowerSettings\9D7815A6-7EE4-497E-8888-515A05F02364" /v DCSettingIndex /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control" /v WaitToKillServiceTimeout /t REG_SZ /d 60000 /f | Out-Null
reg.exe add "HKCU\Control Panel\Desktop" /v AutoEndTasks /t REG_SZ /d 0 /f | Out-Null
reg.exe add "HKCU\Control Panel\Desktop" /v WaitToKillAppTimeout /t REG_SZ /d 20000 /f | Out-Null
reg.exe add "HKCU\Control Panel\Desktop" /v HungAppTimeout /t REG_SZ /d 20000 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoClose /t REG_DWORD /d 1 /f | Out-Null
reg.exe add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoLogOff /t REG_DWORD /d 1 /f | Out-Null
reg.exe add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoClose /t REG_DWORD /d 1 /f | Out-Null
reg.exe add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v NoLogOff /t REG_DWORD /d 1 /f | Out-Null
powercfg.exe /setacvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 0 | Out-Null
powercfg.exe /setdcvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 0 | Out-Null
powercfg.exe /setactive SCHEME_CURRENT | Out-Null
powercfg.exe /change standby-timeout-ac 0 | Out-Null
powercfg.exe /change standby-timeout-dc 0 | Out-Null
powercfg.exe /change hibernate-timeout-ac 0 | Out-Null
powercfg.exe /change hibernate-timeout-dc 0 | Out-Null
powercfg.exe /change monitor-timeout-ac 0 | Out-Null
powercfg.exe /change monitor-timeout-dc 0 | Out-Null
powercfg.exe /change disk-timeout-ac 0 | Out-Null
powercfg.exe /change disk-timeout-dc 0 | Out-Null
powercfg.exe /hibernate off | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Power" /v HibernateEnabled /t REG_DWORD /d 0 /f | Out-Null
$fw = Get-NetFirewallRule -DisplayName 'ShutdownGuard-Block-AIUseAgent-8102' -ErrorAction SilentlyContinue
if (-not $fw) { New-NetFirewallRule -DisplayName 'ShutdownGuard-Block-AIUseAgent-8102' -Direction Inbound -Protocol TCP -LocalPort 8102 -Action Block -Profile Any -Description 'Block remote AIUseAgentDaemon exec API' | Out-Null }
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Power" /v HibernateEnabledDefault /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp" /v MaxIdleTime /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp" /v MaxDisconnectionTime /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp" /v MaxLoginTime /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\Console" /v MaxIdleTime /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\Console" /v MaxDisconnectionTime /t REG_DWORD /d 0 /f | Out-Null
reg.exe add "HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\Console" /v MaxLoginTime /t REG_DWORD /d 0 /f | Out-Null

# 4. 更新状态文件
if (Test-Path "C:\ProgramData\ShutdownGuard\ShutdownGuard.exe") { & "C:\ProgramData\ShutdownGuard\ShutdownGuard.exe" --status | Out-Null }

# 5. 心跳日志（便于验收查看整夜状态）
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public class SGIdle{[StructLayout(LayoutKind.Sequential)]public struct LII{public uint cbSize;public uint dwTime;}[DllImport("user32.dll")]public static extern bool GetLastInputInfo(ref LII l);public static uint Get(){LII l=new LII();l.cbSize=(uint)Marshal.SizeOf(l);GetLastInputInfo(ref l);return ((uint)Environment.TickCount-l.dwTime)/1000;}}' -ErrorAction SilentlyContinue
$idle = [SGIdle]::Get()
$boot = (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
$state = if (Get-Service ShutdownGuard -ErrorAction SilentlyContinue) { (Get-Service ShutdownGuard).Status } else { 'Missing' }
$guards = (Get-Process ShutdownGuard -ErrorAction SilentlyContinue | Measure-Object).Count
$line = "{0} boot={1} idle={2}s service={3} guardProcs={4}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $boot, $idle, $state, $guards
Add-Content -Path "$dir\heartbeat.log" -Value $line -Encoding UTF8
$hb = Get-Item "$dir\heartbeat.log" -ErrorAction SilentlyContinue
if ($hb -and $hb.Length -gt 1048576) { Move-Item "$dir\heartbeat.log" "$dir\heartbeat.old.log" -Force }