# ShutdownGuard post-install verification
$ErrorActionPreference = 'Continue'
$dir = 'C:\ProgramData\ShutdownGuard'
$fail = 0
function Check($name, $ok, $detail) {
    if ($ok) { Write-Host ('PASS  ' + $name + '  ' + $detail) }
    else { Write-Host ('FAIL  ' + $name + '  ' + $detail); $script:fail++ }
}

$svc = Get-Service -Name 'ShutdownGuard' -ErrorAction SilentlyContinue
Check 'service' ($svc -and $svc.Status -eq 'Running') "status=$(if($svc){$svc.Status}else{'Missing'})"
$procs = @(Get-Process -Name 'ShutdownGuard' -ErrorAction SilentlyContinue)
$sessionGuard = @($procs | Where-Object { $_.SessionId -ne 0 })
Check 'processes' ($sessionGuard.Count -ge 1) "total=$($procs.Count) sessionGuard=$($sessionGuard.Count)"

$pbKey = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\381b4222-f694-41f0-9685-ff5bb260df2e\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280'
$pb = (Get-ItemProperty $pbKey -ErrorAction SilentlyContinue).ACSettingIndex
Check 'powerButton' ($pb -eq 0) "ACSettingIndex=$pb (expect 0)"
$fast = (Get-ItemProperty 'HKLM:\SOFTWARE\ecloudsoft\Mirror\Cloudbase' -Name ShutdownFast -ErrorAction SilentlyContinue).ShutdownFast
Check 'ShutdownFast' ($fast -eq 0) "value=$fast (expect 0)"
$wait = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control' -Name WaitToKillServiceTimeout -ErrorAction SilentlyContinue).WaitToKillServiceTimeout
Check 'WaitToKillServiceTimeout' ($wait -eq '60000') "value=$wait (expect 60000)"
$ifeo = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\shutdown.exe' -Name Debugger -ErrorAction SilentlyContinue).Debugger
Check 'shutdown.exe IFEO' ($ifeo -match 'ShutdownGuard.exe') "Debugger=$ifeo"
$request = (powercfg /requests | Out-String)
Check 'power request' ($request -match 'ShutdownGuard') 'powercfg /requests contains ShutdownGuard'
$tasks = @(Get-ScheduledTask -TaskName 'ShutdownGuardSession','ShutdownGuardWatchdog' -ErrorAction SilentlyContinue)
Check 'scheduled tasks' ($tasks.Count -ge 2) "count=$($tasks.Count)"
$noClose = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer' -Name NoClose -ErrorAction SilentlyContinue).NoClose
Check 'NoClose' ($noClose -eq 1) "value=$noClose (expect 1)"
$lock = (Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Personalization' -Name NoLockScreen -ErrorAction SilentlyContinue).NoLockScreen
Check 'NoLockScreen' ($lock -eq 1) "value=$lock (expect 1)"

Write-Host ''
if ($fail -eq 0) { Write-Host 'VERIFY RESULT: ALL PASS'; exit 0 }
else { Write-Host "VERIFY RESULT: $fail FAILED"; exit 1 }
