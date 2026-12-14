$ErrorActionPreference = 'Stop'

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$zipUrl = 'https://github.com/nnsteaa/aegis-overlay/archive/refs/heads/main.zip'
$tempRoot = Join-Path $env:TEMP ('AegisOverlay-install-' + [Guid]::NewGuid().ToString('N'))
$zipPath = Join-Path $tempRoot 'AegisOverlay.zip'
$extractDir = Join-Path $tempRoot 'src'

try {
    New-Item -ItemType Directory -Path $extractDir -Force | Out-Null

    Write-Host 'Downloading Aegis Overlay source from GitHub...' -ForegroundColor Cyan
    Invoke-WebRequest -Uri $zipUrl -OutFile $zipPath -UseBasicParsing

    Write-Host 'Extracting...' -ForegroundColor Cyan
    Expand-Archive -Path $zipPath -DestinationPath $extractDir -Force

    $repoDir = Get-ChildItem -Path $extractDir -Directory | Select-Object -First 1
    if (-not $repoDir) {
        throw 'Extracted archive did not contain a repository folder.'
    }

    $buildScript = Join-Path $repoDir.FullName 'build.ps1'
    $installScript = Join-Path $repoDir.FullName 'install.ps1'
    if (-not (Test-Path $buildScript) -or -not (Test-Path $installScript)) {
        throw 'Required build.ps1 or install.ps1 was not found in the downloaded archive.'
    }

    Write-Host 'Compiling AegisOverlay.exe locally with .NET Framework...' -ForegroundColor Cyan
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $buildScript -Unsigned
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }

    Write-Host 'Installing Aegis Overlay...' -ForegroundColor Cyan
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installScript
    if ($LASTEXITCODE -ne 0) {
        throw "Install failed with exit code $LASTEXITCODE"
    }

    Write-Host ''
    Write-Host 'Aegis Overlay installed! Launch it from the Start Menu -> Aegis Overlay.' -ForegroundColor Green
}
finally {
    if (Test-Path $tempRoot) {
        Remove-Item -Path $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
