# ShutdownGuard maintenance / health check
# Usage:
#   powershell -ExecutionPolicy Bypass -File maintenance.ps1
#   powershell -ExecutionPolicy Bypass -File maintenance.ps1 -Repair
#   powershell -ExecutionPolicy Bypass -File maintenance.ps1 -Backup
param(
    [switch]$Repair,
    [switch]$Backup
)
$ErrorActionPreference = 'Continue'
$dir = 'C:\ProgramData\ShutdownGuard'
$log = Join-Path $dir 'maintenance.log'
$fail = 0
$lines = New-Object System.Collections.Generic.List[string]

function Add-Result($name, $ok, $detail) {
    $tag = if ($ok) { 'PASS' } else { 'FAIL' }
    $line = '{0}  {1,-28} {2}' -f $tag, $name, $detail
    $lines.Add($line)
    Write-Host $line
    if (-not $ok) { $script:fail++ }
}

function Get-RegValue($path, $name) {
    return (Get-ItemProperty $path -Name $name -ErrorAction SilentlyContinue).$name
}

$svc = Get-Service -Name 'ShutdownGuard' -ErrorAction SilentlyContinue
Add-Result 'service' ($svc -and $svc.Status -eq 'Running') "status=$(if($svc){$svc.Status}else{'Missing'})"
$procs = @(Get-Process -Name 'ShutdownGuard' -ErrorAction SilentlyContinue)
$guards = @($procs | Where-Object { $_.SessionId -ne 0 })
Add-Result 'guard processes' ($guards.Count -ge 1) "total=$($procs.Count) sessionGuard=$($guards.Count)"

$pb = Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\381b4222-f694-41f0-9685-ff5bb260df2e\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280' 'ACSettingIndex'
Add-Result 'power button' ($pb -eq 0) "AC=$pb (expect 0)"
$sf = Get-RegValue 'HKLM:\SOFTWARE\ecloudsoft\Mirror\Cloudbase' 'ShutdownFast'
Add-Result 'ShutdownFast' ($sf -eq 0) "value=$sf (expect 0)"
$wk = Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control' 'WaitToKillServiceTimeout'
Add-Result 'WaitToKillServiceTimeout' ($wk -eq '60000') "value=$wk (expect 60000)"
$ifeo = Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\shutdown.exe' 'Debugger'
Add-Result 'shutdown.exe IFEO' ($ifeo -match 'ShutdownGuard.exe') "Debugger=$ifeo"
$tasks = @(Get-ScheduledTask -TaskName 'ShutdownGuardSession','ShutdownGuardWatchdog' -ErrorAction SilentlyContinue)
Add-Result 'scheduled tasks' ($tasks.Count -ge 2) "count=$($tasks.Count)"
$req = (powercfg /requests | Out-String)
Add-Result 'power request' ($req -match 'ShutdownGuard') 'powercfg /requests'
$noClose = Get-RegValue 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' 'NoClose'
Add-Result 'NoClose' ($noClose -eq 1) "value=$noClose (expect 1)"
$lock = Get-RegValue 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Personalization' 'NoLockScreen'
Add-Result 'NoLockScreen' ($lock -eq 1) "value=$lock (expect 1)"
$hib = Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Power' 'HibernateEnabled'
Add-Result 'HibernateEnabled' ($hib -eq 0) "value=$hib (expect 0)"
$rdp = Get-RegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' 'MaxIdleTime'
Add-Result 'RDP MaxIdleTime' ($rdp -eq 0) "value=$rdp (expect 0)"
$hb = Get-Item (Join-Path $dir 'heartbeat.log') -ErrorAction SilentlyContinue
$hbAge = if ($hb) { ((Get-Date) - $hb.LastWriteTime).TotalMinutes } else { 9999 }
Add-Result 'heartbeat age' ($hbAge -lt 15) ('{0:N1} min' -f $hbAge)
$boot = (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
$events = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; Id = 1074; StartTime = $boot } -ErrorAction SilentlyContinue)
Add-Result '1074 since boot' ($events.Count -eq 0) "count=$($events.Count)"
# policy check: SeShutdownPrivilege should not grant to anyone
$policyFile = Join-Path $dir 'maintenance-policy.inf'
secedit /export /areas USER_RIGHTS /cfg $policyFile 2>&1 | Out-Null
$policyText = Get-Content $policyFile -Raw -Encoding Unicode -ErrorAction SilentlyContinue
$badPolicy = $policyText -match '(?m)^SeShutdownPrivilege\s*=\s*\S'
Add-Result 'SeShutdownPrivilege' (-not $badPolicy) 'policy empty (expect empty)'
$fw = Get-NetFirewallRule -DisplayName 'ShutdownGuard-Block-AIUseAgent-8102' -ErrorAction SilentlyContinue
Add-Result 'AI daemon 8102 block' ($fw -and $fw.Action -eq 'Block') "action=$(if($fw){$fw.Action}else{'Missing'})"

if ($Backup) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $zip = Join-Path $dir ("backup-$stamp.zip")
    $items = @('ShutdownGuard.cs','ShutdownGuard.exe','watchdog.ps1','restore.ps1','verify.ps1','maintenance.ps1','README.md','status.json','heartbeat.log','guard.log','secpol_before.inf','secpol_guard.inf') | ForEach-Object { Join-Path $dir $_ } | Where-Object { Test-Path $_ }
    Compress-Archive -Path $items -DestinationPath $zip -CompressionLevel Optimal -Force
    Write-Host "Backup written: $zip"
    $lines.Add("Backup: $zip")
}

if ($Repair) {
    Write-Host '[Repair] running watchdog and restarting service...'
    if (Test-Path (Join-Path $dir 'watchdog.ps1')) {
        powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File (Join-Path $dir 'watchdog.ps1')
    }
    if ($svc -and $svc.Status -ne 'Running') { Start-Service ShutdownGuard -ErrorAction SilentlyContinue }
    Write-Host '[Repair] done'
    $lines.Add('Repair: watchdog executed')
}

$lines | Add-Content -Path $log -Encoding UTF8
Write-Host ''
if ($fail -eq 0) { Write-Host 'MAINTENANCE RESULT: ALL PASS' }
else { Write-Host "MAINTENANCE RESULT: $fail FAILED" }
exit $fail
