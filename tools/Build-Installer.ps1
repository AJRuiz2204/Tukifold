[CmdletBinding(SupportsShouldProcess)]
param([switch] $SignForTesting)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\Tukifold.Package\Tukifold.Package.wapproj'
$manifest = [xml](Get-Content -LiteralPath (Join-Path $root 'src\Tukifold.Package\Package.appxmanifest') -Raw)
$identity = $manifest.Package.Identity
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\MSBuild.exe' |
    Select-Object -First 1
if (!$msbuild) { throw 'Visual Studio MSBuild with MSIX Packaging Tools is required.' }

$output = Join-Path $root 'artifacts\msix\Tukifold-x64'
$signing = @('-p:AppxPackageSigningEnabled=false')
if ($SignForTesting) {
    if ($identity.Publisher -ne 'CN=Deskfold-Provisional' -or $identity.Name -ne 'Tukicoders.Tukifold.Provisional') {
        throw 'Test signing is only available for the provisional Tukifold identity.'
    }

    $output = Join-Path $root 'artifacts\msix\Tukifold-x64-test'
    $friendlyName = 'Tukifold MSIX - local test'
    $now = Get-Date
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object {
            $_.FriendlyName -eq $friendlyName -and $_.Subject -eq $identity.Publisher -and
            $_.HasPrivateKey -and $_.NotBefore -le $now -and $_.NotAfter -gt $now
        } | Sort-Object NotAfter -Descending | Select-Object -First 1

    $action = if ($cert) {
        'Reuse the local Tukifold test certificate and sign the x64 MSIX'
    } else {
        'Create a non-exportable test key in Cert:\CurrentUser\My and sign the x64 MSIX'
    }
    if (!$PSCmdlet.ShouldProcess($output, $action)) { return }
    if (!$cert) {
        $cert = New-SelfSignedCertificate -Type Custom -Subject $identity.Publisher `
            -FriendlyName $friendlyName -CertStoreLocation 'Cert:\CurrentUser\My' `
            -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable `
            -KeyUsage DigitalSignature -NotAfter $now.AddYears(1) `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    }
    $signing = @('-p:AppxPackageSigningEnabled=true', "-p:PackageCertificateThumbprint=$($cert.Thumbprint)")
} elseif (!$PSCmdlet.ShouldProcess($output, 'Build the unsigned x64 MSIX')) { return }

Push-Location $root
try {
    & $msbuild $project -restore -nologo -verbosity:minimal -p:Configuration=Release -p:Platform=x64 `
        -p:AppxBundle=Never -p:UapAppxPackageBuildMode=SideloadOnly "-p:AppxPackageDir=$output\" @signing
    if ($LASTEXITCODE -ne 0) { throw "MSBuild failed with exit code $LASTEXITCODE." }
} finally {
    Pop-Location
}

$name = "Tukifold.Package_$($identity.Version)_x64"
$package = Get-Item -LiteralPath (Join-Path $output "${name}_Test\$name.msix")
if ($SignForTesting) {
    $signature = Get-AuthenticodeSignature -LiteralPath $package.FullName
    if ($signature.Status -eq 'HashMismatch' -or $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {
        throw 'The MSIX signature does not match the package or the selected test certificate.'
    }
    $publicKey = [IO.Path]::ChangeExtension($package.FullName, '.cer')
    Export-Certificate -Cert $cert -FilePath $publicKey -Type CERT -Force | Out-Null
    Get-FileHash -LiteralPath $publicKey -Algorithm SHA256 | Format-List Path, Hash
}
Get-FileHash -LiteralPath $package.FullName -Algorithm SHA256 | Format-List Path, Hash
