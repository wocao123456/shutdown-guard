# ShutdownGuard installer
# Run in an elevated PowerShell (Administrator) on the target Windows machine.
$ErrorActionPreference = 'Continue'
$dir = 'C:\ProgramData\ShutdownGuard'
$src = $PSScriptRoot
New-Item -ItemType Directory -Force $dir | Out-Null

Write-Host '=== [1/8] Copying files ==='
foreach ($f in 'ShutdownGuard.cs','ShutdownGuard.exe','ShutdownTest.cs','ShutdownTest.exe','watchdog.ps1','restore.ps1','README.md','registry-audit.txt','shutdown-fix-report.md') {
    if (Test-Path (Join-Path $src $f)) { Copy-Item (Join-Path $src $f) $dir -Force }
}
Copy-Item "$env:SystemRoot\System32\shutdown.exe" "$dir\shutdown.real.exe" -Force -ErrorAction SilentlyContinue

Write-Host '=== [2/8] Compiling ShutdownGuard.exe (optional) ==='
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (Test-Path $csc) {
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /debug- /out:"$dir\ShutdownGuard.exe" /r:System.dll /r:System.Core.dll /r:System.ServiceProcess.dll /r:System.Management.dll "$dir\ShutdownGuard.cs" 2>&1 | Out-Host
} else {
    Write-Host 'csc.exe not found; using the bundled ShutdownGuard.exe'
}

Write-Host '=== [3/8] Backing up and tightening user rights ==='
secedit /export /areas USER_RIGHTS /cfg "$dir\secpol_before.inf" 2>&1 | Out-Null
$pol = Get-Content "$dir\secpol_before.inf" -Raw -Encoding Unicode
$pol = $pol -replace '(?m)^SeShutdownPrivilege\s*=.*$', 'SeShutdownPrivilege ='
$pol = $pol -replace '(?m)^SeRemoteShutdownPrivilege\s*=.*$', 'SeRemoteShutdownPrivilege ='
[IO.File]::WriteAllText("$dir\secpol_guard.inf", $pol, [Text.Encoding]::Unicode)
Remove-Item "$dir\install.sdb" -Force -ErrorAction SilentlyContinue
cmd.exe /c "echo y| secedit /configure /db `"$dir\install.sdb`" /cfg `"$dir\secpol_guard.inf`" /areas USER_RIGHTS /overwrite" 2>&1 | Out-Host

Write-Host '=== [4/8] Installing Windows service ==='
sc.exe stop ShutdownGuard 2>&1 | Out-Null
Start-Sleep -Seconds 1
sc.exe delete ShutdownGuard 2>&1 | Out-Null
Start-Sleep -Seconds 2
sc.exe create ShutdownGuard binPath= "$dir\ShutdownGuard.exe --service" start= auto obj= LocalSystem DisplayName= "ShutdownGuard Anti-Shutdown Guard" 2>&1 | Out-Host
sc.exe description ShutdownGuard "Anti-shutdown guard: 1074 abort, API IAT hooks, privilege stripping, ACPI power button protection, keep-alive." 2>&1 | Out-Null
sc.exe failure ShutdownGuard reset= 0 actions= restart/1000/restart/5000/restart/10000 2>&1 | Out-Null
sc.exe start ShutdownGuard 2>&1 | Out-Host

Write-Host '=== [5/8] Registering scheduled tasks ==='
$user = "$env:USERDOMAIN\$env:USERNAME"
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval ([TimeSpan]::FromMinutes(1)) -MultipleInstances IgnoreNew
$actSession = New-ScheduledTaskAction -Execute "$dir\ShutdownGuard.exe" -Argument '--session'
$trgLogon = New-ScheduledTaskTrigger -AtLogOn -User $user
Register-ScheduledTask -TaskName 'ShutdownGuardSession' -Action $actSession -Trigger $trgLogon -Principal $principal -Settings $settings -Description 'ShutdownGuard per-session blocker' -Force | Out-Null
$actWatch = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$dir\watchdog.ps1`""
$trgRepeat = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 5) -RepetitionDuration (New-TimeSpan -Days 3650)
Register-ScheduledTask -TaskName 'ShutdownGuardWatchdog' -Action $actWatch -Trigger $trgLogon,$trgRepeat -Principal $principal -Settings $settings -Description 'ShutdownGuard watchdog' -Force | Out-Null

Write-Host '=== [6/8] Installing shutdown.exe IFEO block ==='
$ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\shutdown.exe'
New-Item -Path $ifeo -Force | Out-Null
Set-ItemProperty -Path $ifeo -Name 'Debugger' -Value "`"$dir\ShutdownGuard.exe`" --block" -Type String

Write-Host '=== [7/8] Applying power / lock / shutdown settings ==='
powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "$dir\watchdog.ps1" | Out-Null
Add-MpPreference -ExclusionPath $dir -ErrorAction SilentlyContinue
Add-MpPreference -ExclusionProcess 'ShutdownGuard.exe' -ErrorAction SilentlyContinue

Write-Host '=== [8/8] Starting session guard ==='
Start-Process -FilePath "$dir\ShutdownGuard.exe" -ArgumentList '--session' -WindowStyle Hidden
Start-Sleep -Seconds 3

Write-Host ''
Write-Host '=== Installation complete ==='
Write-Host "Files: $dir"
Write-Host 'Check:'
Write-Host '  sc query ShutdownGuard'
Write-Host '  Get-Process ShutdownGuard'
Write-Host "  Get-Content $dir\status.json"
Write-Host "  Get-Content $dir\guard.log -Tail 50"
Write-Host ''
Write-Host "To restore: powershell -ExecutionPolicy Bypass -File $dir\restore.ps1"
