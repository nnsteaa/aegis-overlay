$ErrorActionPreference = 'Stop'

$sourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\AegisOverlay'
$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$shortcutPath = Join-Path $startMenuDir 'Aegis Overlay.lnk'
$uninstallRegPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AegisOverlay'

$exeSource = Join-Path $sourceDir 'AegisOverlay.exe'
$iconSource = Join-Path $sourceDir 'app.ico'
$readmeSource = Join-Path $sourceDir 'README.md'
$cerSource = Join-Path $sourceDir 'NestorCodeSigning.cer'
$trustSource = Join-Path $sourceDir 'trust-cert.ps1'

if (-not (Test-Path $exeSource)) {
    throw "AegisOverlay.exe not found at $exeSource. Run .\build.ps1 first."
}

New-Item -ItemType Directory -Path $installDir -Force | Out-Null

Copy-Item -Path $exeSource -Destination (Join-Path $installDir 'AegisOverlay.exe') -Force
if (Test-Path $iconSource) {
    Copy-Item -Path $iconSource -Destination (Join-Path $installDir 'app.ico') -Force
}
if (Test-Path $readmeSource) {
    Copy-Item -Path $readmeSource -Destination (Join-Path $installDir 'README.md') -Force
}
if (Test-Path $cerSource) {
    Copy-Item -Path $cerSource -Destination (Join-Path $installDir 'NestorCodeSigning.cer') -Force
    if (Test-Path $trustSource) {
        Copy-Item -Path $trustSource -Destination (Join-Path $installDir 'trust-cert.ps1') -Force
    }
}

# Migrate settings.ini from previous AegisHUD install if destination settings.ini doesn't exist yet
$destSettings = Join-Path $installDir 'settings.ini'
$oldAegisSettings = Join-Path $env:LOCALAPPDATA 'Programs\AegisHUD\settings.ini'
if (-not (Test-Path $destSettings) -and (Test-Path $oldAegisSettings)) {
    Copy-Item -Path $oldAegisSettings -Destination $destSettings -Force -ErrorAction SilentlyContinue
}

$uninstallScript = @'
$ErrorActionPreference = 'SilentlyContinue'

$installDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$shortcutPath = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Aegis Overlay.lnk'
$uninstallRegPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AegisOverlay'

Stop-Process -Name 'AegisOverlay' -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

if (Test-Path $shortcutPath) {
    Remove-Item -Path $shortcutPath -Force -ErrorAction SilentlyContinue
}

try {
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & schtasks.exe /delete /tn 'AegisOverlay' /f 2>$null | Out-Null
    $ErrorActionPreference = $prevPref
} catch {}

if (Test-Path $uninstallRegPath) {
    Remove-Item -Path $uninstallRegPath -Recurse -Force -ErrorAction SilentlyContinue
}

$cmd = "timeout /t 1 /nobreak >nul & rmdir /s /q `"$installDir`""
Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', $cmd -WindowStyle Hidden

Write-Output 'Aegis Overlay has been uninstalled.'
'@

$uninstallPath = Join-Path $installDir 'uninstall.ps1'
Set-Content -Path $uninstallPath -Value $uninstallScript -Encoding UTF8

$installedExe = Join-Path $installDir 'AegisOverlay.exe'

if (-not (Test-Path $startMenuDir)) {
    New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null
}

$wsh = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $installedExe
$shortcut.WorkingDirectory = $installDir
$shortcut.IconLocation = "$installedExe,0"
$shortcut.Description = 'Aegis Overlay - Performance Overlay, Clock & Input Locker by Nestor'
$shortcut.Save()

New-Item -Path $uninstallRegPath -Force | Out-Null
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayName' -Value 'Aegis Overlay' -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayVersion' -Value '1.0.0' -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'Publisher' -Value 'Nestor' -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'InstallLocation' -Value $installDir -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayIcon' -Value $installedExe -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'UninstallString' -Value "powershell.exe -ExecutionPolicy Bypass -File `"$uninstallPath`"" -Type String
Set-ItemProperty -Path $uninstallRegPath -Name 'EstimatedSize' -Value 150 -Type DWord
Set-ItemProperty -Path $uninstallRegPath -Name 'NoModify' -Value 1 -Type DWord
Set-ItemProperty -Path $uninstallRegPath -Name 'NoRepair' -Value 1 -Type DWord

# Safely clean up superseded AegisHUD install (ignore lock errors if old AegisHUD is still running)
$oldHudDir = Join-Path $env:LOCALAPPDATA 'Programs\AegisHUD'
$oldHudShortcut = Join-Path $startMenuDir 'AegisHUD.lnk'
$oldHudReg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AegisHUD'

if (Test-Path $oldHudShortcut) {
    Remove-Item -Path $oldHudShortcut -Force -ErrorAction SilentlyContinue
}
if (Test-Path $oldHudReg) {
    Remove-Item -Path $oldHudReg -Recurse -Force -ErrorAction SilentlyContinue
}
try {
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & schtasks.exe /delete /tn 'AegisHUD' /f 2>$null | Out-Null
    $ErrorActionPreference = $prevPref
} catch {}
if (Test-Path $oldHudDir) {
    Remove-Item -Path $oldHudDir -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Output "Installed to: $installDir"
Write-Output "Start Menu shortcut: $shortcutPath"
Write-Output "Registered in Installed Apps: $uninstallRegPath"
