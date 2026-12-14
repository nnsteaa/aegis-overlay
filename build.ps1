param(
    [switch]$NoManifest,
    [switch]$Unsigned,
    [string]$SignerName = 'Nestor'
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$cscPath = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sourcePath = Join-Path $scriptDir 'Program.cs'
$manifestPath = Join-Path $scriptDir 'app.manifest'
$iconPath = Join-Path $scriptDir 'app.ico'
$cerPath = Join-Path $scriptDir ($SignerName + 'CodeSigning.cer')

if (-not (Test-Path $cscPath)) {
    throw "C# compiler not found at $cscPath"
}

$cscArgs = @(
    '/platform:x64',
    '/target:winexe',
    '/optimize+',
    '/nologo',
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Management.dll'
)

if (Test-Path $iconPath) {
    $cscArgs += "/win32icon:$iconPath"
}

if ($NoManifest) {
    $outputPath = Join-Path $scriptDir 'AegisOverlay_selftest.exe'
} else {
    $outputPath = Join-Path $scriptDir 'AegisOverlay.exe'
    $cscArgs += "/win32manifest:$manifestPath"
}

$cscArgs += "/out:$outputPath"
$cscArgs += $sourcePath

& $cscPath @cscArgs

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Output "Built: $outputPath"

if (-not $NoManifest -and -not $Unsigned) {
    $now = Get-Date
    $subject = "CN=$SignerName"
    $cert = Get-ChildItem -Path 'Cert:\CurrentUser\My' -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -eq $subject -and $_.HasPrivateKey -and $_.NotAfter -gt $now } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if (-not $cert) {
        $cert = New-SelfSignedCertificate `
            -Type CodeSigningCert `
            -Subject $subject `
            -FriendlyName "$SignerName Code Signing" `
            -CertStoreLocation 'Cert:\CurrentUser\My' `
            -NotAfter ($now.AddYears(5))
        Write-Output "Created code-signing certificate: $($cert.Thumbprint)"
    }

    Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
    $sig = Set-AuthenticodeSignature -FilePath $outputPath -Certificate $cert -HashAlgorithm SHA256

    if (-not $sig -or -not $sig.SignerCertificate -or ($sig.SignerCertificate.Subject -ne $subject)) {
        throw "Authenticode signing failed or signer mismatch."
    }

    Write-Output "Signed: $($sig.SignerCertificate.Subject) Status=$($sig.Status)"
}
