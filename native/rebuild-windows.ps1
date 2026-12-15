# Build a release candidate without changing the checked-in DLL or installed dependencies.
[CmdletBinding()]
param(
    [string] $SdkArchive,
    [string] $OpenSslArchive
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$cache = Join-Path (Split-Path -Parent $PSScriptRoot) '.scratch/native-build'
$stage = Join-Path $cache ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage -Force | Out-Null

function Expand-PinnedArchive([string] $Archive, [string] $Url, [string] $Hash) {
    if (-not $Archive) {
        $Archive = Join-Path $cache "$Hash.zip"
        if (-not (Test-Path -LiteralPath $Archive)) {
            $download = Join-Path $stage "$Hash.zip"
            Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $download
            if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $Hash) {
                throw "Download did not match pinned SHA-256 for $Url"
            }
            Move-Item -LiteralPath $download -Destination $Archive
        }
    }
    if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $Hash) {
        throw "Archive did not match pinned SHA-256 for $Url"
    }
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $Archive).Path, $stage)
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
Expand-PinnedArchive $SdkArchive 'https://ftp.perforce.com/perforce/r25.2/bin.ntx64/p4api_vs2022_static_openssl3.5.zip' 'cce2eac5244b5e4cde84e12d379602c97dd6a1c66053618fadaf1250a90cd977'
Expand-PinnedArchive $OpenSslArchive 'https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-3.5.10.zip' '4526dede16e734b270873920ff5c49b3902bdc00c63dd8fb140e76d225553c98'
$source = Join-Path $stage 'native'
New-Item -ItemType Directory -Path $source | Out-Null
Copy-Item -Path "$PSScriptRoot/*.cpp", "$PSScriptRoot/*.h", "$PSScriptRoot/build.ps1" -Destination $source
& "$source/build.ps1" -P4ApiRoot "$stage/p4api-2025.2.3148719-vs2022_static" -OpenSslRoot "$stage/x64" -Configuration Release
Get-FileHash -LiteralPath "$source/perforce_native.dll" -Algorithm SHA256 | Format-List Path, Hash
