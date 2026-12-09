# ShutdownGuard installer — run elevated on the target Windows machine.
$ErrorActionPreference = 'Continue'
$dir = 'C:\ProgramData\ShutdownGuard'
$src = $PSScriptRoot

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Host 'ERROR: Please run this script as Administrator.'
    exit 1
}

Write-Host '=== [1/10] Stop old service / processes / tasks ==='
sc.exe stop ShutdownGuard 2>&1 | Out-Null
Start-Sleep -Seconds 1
Get-Process ShutdownGuard -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
sc.exe delete ShutdownGuard 2>&1 | Out-Null
Start-Sleep -Seconds 2
Unregister-ScheduledTask -TaskName 'ShutdownGuardSession' -Confirm:$false -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName 'ShutdownGuardWatchdog' -Confirm:$false -ErrorAction SilentlyContinue

Write-Host '=== [2/10] Create folder and allow Defender exclusion ==='
New-Item -ItemType Directory -Force $dir | Out-Null
Add-MpPreference -ExclusionPath $dir -ErrorAction SilentlyContinue
Add-MpPreference -ExclusionProcess 'ShutdownGuard.exe' -ErrorAction SilentlyContinue

Write-Host '=== [3/10] Copy and unblock files ==='
$copyList = @(
    'ShutdownGuard.cs','ShutdownGuard.exe','ShutdownTest.cs','ShutdownTest.exe',
    'watchdog.ps1','restore.ps1','verify.ps1','maintenance.ps1','install.ps1','README.md','MAINTENANCE.md','SECOND-CHECK.md','GLOBAL-SCAN-2026-12-09.md','INCIDENT-2026-12-09-1349.md',
    'registry-audit.txt','shutdown-fix-report.md'
)
foreach ($f in $copyList) {
    $p = Join-Path $src $f
    if (Test-Path $p) {
        Copy-Item $p $dir -Force
        Unblock-File (Join-Path $dir $f) -ErrorAction SilentlyContinue
    }
}
Copy-Item "$env:SystemRoot\System32\shutdown.exe" "$dir\shutdown.real.exe" -Force -ErrorAction SilentlyContinue

Write-Host '=== [4/10] Compile ShutdownGuard.exe (optional) ==='
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (Test-Path $csc) {
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /debug- /out:"$dir\ShutdownGuard.exe" `
        /r:System.dll /r:System.Core.dll /r:System.ServiceProcess.dll /r:System.Management.dll "$dir\ShutdownGuard.cs" 2>&1 | Out-Host
    if (-not (Test-Path "$dir\ShutdownGuard.exe")) { Write-Host 'Compile failed; using bundled exe.' }
} else {
    Write-Host 'csc.exe not found; using bundled ShutdownGuard.exe'
}

Write-Host '=== [5/10] Backup and tighten user rights ==='
if (-not (Test-Path "$dir\secpol_before.inf")) {
    secedit /export /areas USER_RIGHTS /cfg "$dir\secpol_before.inf" 2>&1 | Out-Null
} else {
    Write-Host 'Existing secpol_before.inf kept (original user-rights backup).'
}
$pol = Get-Content "$dir\secpol_before.inf" -Raw -Encoding Unicode
$pol = $pol -replace '(?m)^SeShutdownPrivilege\s*=.*$', 'SeShutdownPrivilege ='
$pol = $pol -replace '(?m)^SeRemoteShutdownPrivilege\s*=.*$', 'SeRemoteShutdownPrivilege ='
[IO.File]::WriteAllText("$dir\secpol_guard.inf", $pol, [Text.Encoding]::Unicode)
Remove-Item "$dir\install.sdb" -Force -ErrorAction SilentlyContinue
cmd.exe /c "echo y| secedit /configure /db `"$dir\install.sdb`" /cfg `"$dir\secpol_guard.inf`" /areas USER_RIGHTS /overwrite" 2>&1 | Out-Host

Write-Host '=== [6/10] Install Windows service ==='
sc.exe create ShutdownGuard binPath= "$dir\ShutdownGuard.exe --service" start= auto obj= LocalSystem DisplayName= "ShutdownGuard Anti-Shutdown Guard" 2>&1 | Out-Host
sc.exe description ShutdownGuard "Anti-shutdown guard: 1074 abort, API IAT hooks, privilege stripping, ACPI power button protection, keep-alive." 2>&1 | Out-Null
sc.exe failure ShutdownGuard reset= 0 actions= restart/1000/restart/5000/restart/10000 2>&1 | Out-Null
sc.exe start ShutdownGuard 2>&1 | Out-Host
Start-Sleep -Seconds 2

Write-Host '=== [7/10] Register scheduled tasks ==='
$user = "$env:USERDOMAIN\$env:USERNAME"
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval ([TimeSpan]::FromMinutes(1)) -MultipleInstances IgnoreNew
$actSession = New-ScheduledTaskAction -Execute "$dir\ShutdownGuard.exe" -Argument '--session'
$trgLogon = New-ScheduledTaskTrigger -AtLogOn -User $user
Register-ScheduledTask -TaskName 'ShutdownGuardSession' -Action $actSession -Trigger $trgLogon -Principal $principal -Settings $settings -Description 'ShutdownGuard per-session blocker' -Force | Out-Null
$actWatch = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$dir\watchdog.ps1`""
$trgRepeat = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 5) -RepetitionDuration (New-TimeSpan -Days 3650)
Register-ScheduledTask -TaskName 'ShutdownGuardWatchdog' -Action $actWatch -Trigger $trgLogon,$trgRepeat -Principal $principal -Settings $settings -Description 'ShutdownGuard watchdog' -Force | Out-Null

Write-Host '=== [8/10] Install shutdown.exe IFEO block ==='
$ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\shutdown.exe'
New-Item -Path $ifeo -Force | Out-Null
Set-ItemProperty -Path $ifeo -Name 'Debugger' -Value "`"$dir\ShutdownGuard.exe`" --block" -Type String

Write-Host '=== [9/10] Apply power / lock / shutdown settings ==='
powercfg.exe /hibernate off | Out-Null
auditpol /set /subcategory:"{0CCE922B-69AE-11D9-BED3-505054503030}" /success:enable /failure:enable | Out-Null
$fw = Get-NetFirewallRule -DisplayName 'ShutdownGuard-Block-AIUseAgent-8102' -ErrorAction SilentlyContinue
if (-not $fw) { New-NetFirewallRule -DisplayName 'ShutdownGuard-Block-AIUseAgent-8102' -Direction Inbound -Protocol TCP -LocalPort 8102 -Action Block -Profile Any -Description 'Block remote AIUseAgentDaemon exec API' | Out-Null }
powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "$dir\watchdog.ps1" | Out-Null

Write-Host '=== [10/10] Start session guard and verify ==='
Start-Process -FilePath "$dir\ShutdownGuard.exe" -ArgumentList '--session' -WindowStyle Hidden
Start-Sleep -Seconds 3
if (Test-Path "$dir\verify.ps1") {
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$dir\verify.ps1"
}

Write-Host ''
Write-Host '=== Installation complete ==='
Write-Host "Files: $dir"
Write-Host "Check: Get-Content $dir\status.json"
Write-Host "Log:   Get-Content $dir\guard.log -Tail 50"
Write-Host "Restore: powershell -ExecutionPolicy Bypass -File $dir\restore.ps1"
