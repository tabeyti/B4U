# Restore missing runtime DLLs for the checked-in Windows x64 bridge, or verify a staged release.
[CmdletBinding()]
param(
    [string] $Root = (Split-Path -Parent $PSScriptRoot),
    [string] $ArchivePath,
    [switch] $VerifyOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$native = Join-Path $Root 'Native'
$archiveHash = '1870b15bf6749e65ffbbadf52cdff3ee0e9f02943550bf4395574bb432af3eb8'
$runtime = @{
    'libcrypto-1_1-x64.dll' = 'ba485625776661186e664cc1fb5b5b460a96406fe05ac2f17ead060eabdd7f84'
    'libssl-1_1-x64.dll' = 'a2a8ca61ed7490251332e9792f797e76fbcd3afda51d8fed6cc8e7165faae295'
}
$notices = @{
    'Perforce-P4API-2025.2.2907753-client-notices.txt' = 'eda33ecc68b38e5a92a6960ce3b0869707a6aeb7c020170a03f3aa7e826f16f8'
    'Perforce-P4API-2025.2.2907753.txt' = '68fda220c2be84dbffdc88e524ee87225426d60585f4c9ac9d152125a91a0685'
    'Perforce-P4API-zlib-1.2.11.txt' = '942755efa272dbfbcd7afea7a38556801e36c16dcad002d572378367094a2593'
    'curl-8.16.0.txt' = 'e18f1989333b70044b2adfb7dc2f905d0119dbdcac3bc9f4bc9d540e3a29de5b'
    'OpenSSL-1.1.1w.txt' = 'c32913b33252e71190af2066f08115c69bc9fddadf3bf29296e20c835389841c'
}

function Assert-DistributionHash([string] $Path, [string] $Expected) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing distribution file: $Path" }
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash
    if ($actual -ne $Expected) {
        throw "Unrecognized SHA-256 for $Path ($actual). Review native inputs and notices before updating pins."
    }
}

Assert-DistributionHash (Join-Path $native 'perforce_native.dll') '7fc5dbc9372beb0eedc831c3d8885ddc1f5f81788b1caa035f4f8c98ba015776'
foreach ($name in $notices.Keys) {
    Assert-DistributionHash (Join-Path $Root "third-party-licenses/$name") $notices[$name]
}
foreach ($name in 'LICENSE', 'THIRD_PARTY_NOTICES.md') {
    if ((Get-Item -LiteralPath (Join-Path $Root $name)).Length -eq 0) { throw "Empty notice: $name" }
}

$missing = @($runtime.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $native $_)) })
if ($missing.Count -and -not $VerifyOnly) {
    if (-not $ArchivePath) {
        $cache = Join-Path $Root '.scratch'
        New-Item -ItemType Directory -Path $cache -Force | Out-Null
        $ArchivePath = Join-Path $cache "openssl-1.1.1w-$archiveHash.zip"
        if (-not (Test-Path -LiteralPath $ArchivePath)) {
            Invoke-WebRequest -UseBasicParsing -Uri 'https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-1.1.1w.zip' -OutFile $ArchivePath
        }
    }
    Assert-DistributionHash $ArchivePath $archiveHash
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $ArchivePath).Path)
    try {
        foreach ($name in $missing) {
            $entry = $archive.GetEntry("openssl-1.1/x64/bin/$name")
            if (!$entry) { throw "Missing x64 runtime in OpenSSL archive: $name" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $native $name))
        }
    }
    finally { $archive.Dispose() }
}
foreach ($name in $runtime.Keys) {
    Assert-DistributionHash (Join-Path $native $name) $runtime[$name]
}
Write-Host 'Verified Windows x64 bridge, runtime DLLs and third-party notices.'
