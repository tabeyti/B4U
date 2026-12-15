param(
    [string]$Uri = "https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-3.5.10.zip",

    [string]$ArchivePath = "",

    [string]$Destination = "",

    [string]$Sha256 = "4526dede16e734b270873920ff5c49b3902bdc00c63dd8fb140e76d225553c98",

    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-ArchiveKind {
    param([string]$Path)

    $lower = $Path.ToLowerInvariant()
    if ($lower.EndsWith(".zip")) { return "zip" }
    if ($lower.EndsWith(".tar.gz") -or $lower.EndsWith(".tgz")) { return "tgz" }
    throw "Unsupported archive type for '$Path'. Expected .zip, .tar.gz, or .tgz."
}

function Resolve-DestinationPath {
    param(
        [string]$RepoRoot,
        [string]$DestinationPath
    )

    if ([string]::IsNullOrWhiteSpace($DestinationPath)) {
        return Join-Path $RepoRoot "native/openssl-3.5.10"
    }

    if ([System.IO.Path]::IsPathRooted($DestinationPath)) {
        return $DestinationPath
    }

    return Join-Path $RepoRoot $DestinationPath
}

function Test-OpenSslRoot {
    param([string]$Path)

    $headerPath = Join-Path $Path "include\openssl\ssl.h"
    $libCryptoPath = Join-Path $Path "lib\libcrypto.lib"
    $legacyCryptoPath = Join-Path $Path "lib\ssleay32.lib"
    $libSslPath = Join-Path $Path "lib\libssl.lib"
    $legacySslPath = Join-Path $Path "lib\libeay32.lib"

    $hasHeader = Test-Path $headerPath
    $hasCrypto = (Test-Path $libCryptoPath) -or (Test-Path $legacyCryptoPath)
    $hasSsl = (Test-Path $libSslPath) -or (Test-Path $legacySslPath)

    return ($hasHeader -and $hasCrypto -and $hasSsl)
}

function Find-OpenSslRoot {
    param([string]$SearchRoot)

    if (Test-OpenSslRoot -Path $SearchRoot) {
        return $SearchRoot
    }

    $x64 = Join-Path $SearchRoot "x64"
    if (Test-OpenSslRoot -Path $x64) { return $x64 }
    $dirs = Get-ChildItem -Path $SearchRoot -Directory -Recurse -ErrorAction SilentlyContinue
    foreach ($d in $dirs) {
        if (Test-OpenSslRoot -Path $d.FullName) {
            return $d.FullName
        }
    }

    return $null
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$destinationPath = Resolve-DestinationPath -RepoRoot $repoRoot -DestinationPath $Destination

$sourceArchivePath = ""
if (-not [string]::IsNullOrWhiteSpace($ArchivePath)) {
    $sourceArchivePath = (Resolve-Path $ArchivePath).Path
}

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) "b4u-openssl-$([guid]::NewGuid())"
$downloadArchivePath = ""
$extractRoot = Join-Path $tempDir "extract"


New-Item -ItemType Directory -Path $tempDir | Out-Null
New-Item -ItemType Directory -Path $extractRoot | Out-Null

if ([string]::IsNullOrWhiteSpace($sourceArchivePath)) {
    if ([string]::IsNullOrWhiteSpace($Uri)) {
        throw "Either -ArchivePath or -Uri must be provided."
    }

    $archiveName = [System.IO.Path]::GetFileName(([Uri]$Uri).AbsolutePath)
    if ([string]::IsNullOrWhiteSpace($archiveName)) {
        throw "Could not determine archive file name from URI: $Uri"
    }

    $downloadArchivePath = Join-Path $tempDir $archiveName
    Write-Host "Downloading OpenSSL package from $Uri ..."
    Invoke-WebRequest -Uri $Uri -OutFile $downloadArchivePath
    $sourceArchivePath = $downloadArchivePath
}
else {
    Write-Host "Using local OpenSSL archive: $sourceArchivePath"
}

if (-not [string]::IsNullOrWhiteSpace($Sha256)) {
    $actual = (Get-FileHash -Algorithm SHA256 -Path $sourceArchivePath).Hash
    if (-not $actual.Equals($Sha256, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "SHA256 mismatch. Expected '$Sha256' but got '$actual'."
    }
    Write-Host "SHA256 verified."
}

$kind = Get-ArchiveKind -Path $sourceArchivePath
Write-Host "Extracting archive ($kind) ..."

if ($kind -eq "zip") {
    Expand-Archive -Path $sourceArchivePath -DestinationPath $extractRoot -Force
}
else {
    tar -xzf $sourceArchivePath -C $extractRoot
}

$resolvedRoot = Find-OpenSslRoot -SearchRoot $extractRoot
if ($null -eq $resolvedRoot) {
    throw "Archive does not contain expected OpenSSL layout (include\\openssl + lib\\*.lib)."
}

if (-not (Test-Path $destinationPath)) {
    New-Item -ItemType Directory -Path $destinationPath | Out-Null
}

$copyForce = @{}
if ($Force) {
    $copyForce["Force"] = $true
}

Copy-Item -Path (Join-Path $resolvedRoot "*") -Destination $destinationPath -Recurse @copyForce

Write-Host "OpenSSL package root detected at: $resolvedRoot"
Write-Host "OpenSSL files copied to: $destinationPath"
Write-Host "Build with .\native\build.ps1 -OpenSslRoot `"$destinationPath`""
