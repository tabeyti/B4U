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
$archiveHash = '4526dede16e734b270873920ff5c49b3902bdc00c63dd8fb140e76d225553c98'
$runtime = @{
    'libcrypto-3-x64.dll' = '56b75822cb42bc11f0ecee0bbbe16e9dee48a7ce86b46b937580ca56933609c6'
    'libssl-3-x64.dll' = '26f2d0fe2cdda9e4985fc0bab325533cb3e2e63a6d655f46caa676b901c5580a'
}
$notices = @{
    'microsoft.windowsdesktop.app.runtime.win-x64-11.0.0.txt' = 'cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310'
    'microsoft.netcore.app.runtime.win-x64-11.0.0.txt' = 'f0e40447e8f7d0fff368901fd53d9041c3bca7414826ed7ec0182fe179703a38'
    'Application-dependencies.txt' = '264ab98c2c3c7e3477f213dc4625a9a78f882d39f94dbf9c313679fa5c863fd6'
    'Perforce-P4API-2025.2.3148719-client-notices.txt' = '3be35cfbc89f1301eba307d949bb15ba143534fe4d40baa2ca78318840eac593'
    'Perforce-P4API-2025.2.3148719.txt' = '68fda220c2be84dbffdc88e524ee87225426d60585f4c9ac9d152125a91a0685'
    'Perforce-P4API-zlib-1.2.11.txt' = '942755efa272dbfbcd7afea7a38556801e36c16dcad002d572378367094a2593'
    'curl-8.23.0.txt' = '82f2f4427d6545ee5aaac4f0b80428da6cc8ba41c2cf5da3a03680ec327b9681'
    'OpenSSL-3.5.10.txt' = '9568a2b155e66ac3e0ba1fd80b52b827b9460e6cf6f233125e7cbca8e206ddc3'
}

function Assert-DistributionHash([string] $Path, [string] $Expected) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing distribution file: $Path" }
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash
    if ($actual -ne $Expected) {
        throw "Unrecognized SHA-256 for $Path ($actual). Review native inputs and notices before updating pins."
    }
}

Assert-DistributionHash (Join-Path $native 'perforce_native.dll') '289c63d5dcfaf4fc65a7870ee57901a8b0b14d39719dc6879b40ea46e91bb46b'
foreach ($name in $notices.Keys) {
    Assert-DistributionHash (Join-Path $Root "third-party-licenses/$name") $notices[$name]
}
foreach ($name in 'LICENSE', 'THIRD_PARTY_NOTICES.md') {
    if ((Get-Item -LiteralPath (Join-Path $Root $name)).Length -eq 0) { throw "Empty notice: $name" }
}

if ($VerifyOnly -and (Test-Path -LiteralPath (Join-Path $Root "B4U.exe")) -and (Get-ChildItem -LiteralPath $native -Filter 'lib*-1_1-x64.dll')) {
    throw 'Legacy OpenSSL runtime detected in the release. Use a fresh staging directory.'
}

$missing = @($runtime.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $native $_)) })
if ($missing.Count -and -not $VerifyOnly) {
    if (-not $ArchivePath) {
        $cache = Join-Path $Root '.scratch'
        New-Item -ItemType Directory -Path $cache -Force | Out-Null
        $ArchivePath = Join-Path $cache "openssl-3.5.10-$archiveHash.zip"
        if (-not (Test-Path -LiteralPath $ArchivePath)) {
            Invoke-WebRequest -UseBasicParsing -Uri 'https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-3.5.10.zip' -OutFile $ArchivePath
        }
    }
    Assert-DistributionHash $ArchivePath $archiveHash
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $ArchivePath).Path)
    try {
        foreach ($name in $missing) {
            $entry = $archive.GetEntry("x64/bin/$name")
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
