$ErrorActionPreference = 'Stop'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error 'Please run trust-cert.ps1 from an Administrator PowerShell window.'
    exit 1
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$cerPath = Join-Path $scriptDir 'NestorCodeSigning.cer'

if (-not (Test-Path $cerPath)) {
    throw "Certificate file not found at $cerPath"
}

Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\LocalMachine\Root' | Out-Null
Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\LocalMachine\TrustedPublisher' | Out-Null

Write-Output 'Imported Nestor code-signing certificate into LocalMachine\Root and TrustedPublisher.'
Write-Output 'Windows UAC will now recognize AegisOverlay.exe with Verified publisher: Nestor.'
