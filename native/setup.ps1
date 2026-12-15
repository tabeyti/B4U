<#
.SYNOPSIS
    One-stop setup for B4U native Perforce bridge dependencies.

.DESCRIPTION
    This script:
    1. Installs/bootstraps vcpkg if not present
    2. Installs required vcpkg packages (OpenSSL 1.1.1, curl, sqlite3) as x64-windows-static
    3. Downloads and extracts the P4API SDK to a local cache (not in repo)
    4. Downloads and extracts Perforce Swarm and P4V HTML documentation into repo tmp/

    After running this script, use build.ps1 to compile the native bridge.

.PARAMETER P4ApiUri
    Optional URL to the Perforce P4API archive (vs2022_static_openssl1.1.1 variant).

.PARAMETER PerforceReleaseVersion
    Perforce release version segment used to build default download URIs (for example r25.2).

.PARAMETER P4ApiSha256
    Optional SHA256 hash to verify the P4API download.

.PARAMETER VcpkgRoot
    Path to vcpkg installation. Defaults to $env:USERPROFILE\vcpkg.

.PARAMETER P4ApiRoot
    Path to extract P4API. Defaults to $env:USERPROFILE\.ugs-native\p4api.

.PARAMETER Force
    Force re-download/re-install of dependencies even if they exist.

.EXAMPLE
    .\setup.ps1

.EXAMPLE
    .\setup.ps1 -Force
#>

param(
    [string]$PerforceReleaseVersion = "r25.2",
    [string]$P4ApiUri = "",
    [string]$P4ApiSha256 = "",
    [string]$VcpkgRoot = "$env:USERPROFILE\vcpkg",
    [string]$P4ApiRoot = "$env:USERPROFILE\.ugs-native\p4api",
    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($P4ApiUri)) {
    $P4ApiUri = "https://ftp.perforce.com/perforce/$PerforceReleaseVersion/bin.ntx64/p4api_vs2022_static_openssl1.1.1.zip"
    if ($PerforceReleaseVersion -eq "r25.2" -and !$P4ApiSha256) {
        $P4ApiSha256 = "9f0b409b3422055ff7234c85b0c214c0f7865590cece0f53b85da1a26e5ef39e"
    }
}

$repoRoot = Split-Path $PSScriptRoot -Parent
$tmpRoot = Join-Path $repoRoot "tmp"
$perforceDocs = @(
    @{
        Name = "swarm_html"
        Uri = "https://ftp.perforce.com/perforce/$PerforceReleaseVersion/doc/manuals/swarm_html.zip"
        Destination = Join-Path $tmpRoot "swarm_html"
    },
    @{
        Name = "p4v_html"
        Uri = "https://ftp.perforce.com/perforce/$PerforceReleaseVersion/doc/manuals/p4v_html.zip"
        Destination = Join-Path $tmpRoot "p4v_html"
    }
)

# -----------------------------------------------------------------------------
# Helper Functions
# -----------------------------------------------------------------------------

function Write-Step {
    param([string]$Message)
    Write-Host "`n>> $Message" -ForegroundColor Cyan
}

function Write-Success {
    param([string]$Message)
    Write-Host "   [OK] $Message" -ForegroundColor Green
}

function Write-Skip {
    param([string]$Message)
    Write-Host "   [SKIP] $Message" -ForegroundColor Yellow
}

function Get-ArchiveKind {
    param([string]$Path)
    $lower = $Path.ToLowerInvariant()
    if ($lower.EndsWith(".zip")) { return "zip" }
    if ($lower.EndsWith(".tar.gz") -or $lower.EndsWith(".tgz")) { return "tgz" }
    throw "Unsupported archive type for '$Path'. Expected .zip, .tar.gz, or .tgz."
}

function Test-P4ApiValid {
    param([string]$Path)
    if (-not (Test-Path $Path)) { return $false }
    $headerPath = Join-Path $Path "include\p4\clientapi.h"
    $libPath = Join-Path $Path "lib\libclient.lib"
    return (Test-Path $headerPath) -and (Test-Path $libPath)
}

function Test-VcpkgPackageInstalled {
    param(
        [string]$VcpkgRoot,
        [string]$Package,
        [string]$Triplet = "x64-windows-static"
    )
    
    $installedDir = Join-Path $VcpkgRoot "installed\$Triplet"
    
    # Check for actual library files instead of relying on vcpkg list
    switch ($Package) {
        "openssl" {
            $sslLib = Join-Path $installedDir "lib\libssl.lib"
            $cryptoLib = Join-Path $installedDir "lib\libcrypto.lib"
            return (Test-Path $sslLib) -and (Test-Path $cryptoLib)
        }
        "curl" {
            $curlLib = Join-Path $installedDir "lib\libcurl.lib"
            return Test-Path $curlLib
        }
        "sqlite3" {
            $sqliteLib = Join-Path $installedDir "lib\sqlite3.lib"
            return Test-Path $sqliteLib
        }
        default {
            # Fallback to vcpkg list
            $vcpkgExe = Join-Path $VcpkgRoot "vcpkg.exe"
            if (-not (Test-Path $vcpkgExe)) { return $false }
            $listOutput = & $vcpkgExe list "${Package}:${Triplet}" 2>$null
            return ($null -ne $listOutput) -and ($listOutput -match $Package)
        }
    }
}

# -----------------------------------------------------------------------------
# Step 1: vcpkg Installation
# -----------------------------------------------------------------------------

Write-Step "Checking vcpkg installation at $VcpkgRoot"

$vcpkgExe = Join-Path $VcpkgRoot "vcpkg.exe"
$needsBootstrap = $false

if (-not (Test-Path $VcpkgRoot)) {
    Write-Host "   vcpkg not found. Cloning..."
    git clone https://github.com/microsoft/vcpkg $VcpkgRoot
    if ($LASTEXITCODE -ne 0) { throw "Failed to clone vcpkg" }
    $needsBootstrap = $true
}
elseif (-not (Test-Path $vcpkgExe)) {
    $needsBootstrap = $true
}

if ($needsBootstrap) {
    Write-Host "   Bootstrapping vcpkg..."
    $bootstrapScript = Join-Path $VcpkgRoot "bootstrap-vcpkg.bat"
    & $bootstrapScript
    if ($LASTEXITCODE -ne 0) { throw "Failed to bootstrap vcpkg" }
}

Write-Success "vcpkg ready at $VcpkgRoot"

# -----------------------------------------------------------------------------
# Step 2: vcpkg Packages
# -----------------------------------------------------------------------------

Write-Step "Installing vcpkg packages (x64-windows-static)"

$packages = @(
    "openssl",
    "curl[core,ssl]",
    "sqlite3"
)

$triplet = "x64-windows-static"

foreach ($pkg in $packages) {
    $pkgName = $pkg -replace '\[.*\]', ''
    
    if (-not $Force -and (Test-VcpkgPackageInstalled -VcpkgRoot $VcpkgRoot -Package $pkgName -Triplet $triplet)) {
        Write-Skip "$pkg already installed"
        continue
    }
    
    Write-Host "   Installing $pkg..."
    & $vcpkgExe install "${pkg}:${triplet}"
    if ($LASTEXITCODE -ne 0) { throw "Failed to install $pkg" }
    Write-Success "$pkg installed"
}

# Verify OpenSSL version is 1.1.x (required for P4API compatibility)
$opensslInclude = Join-Path $VcpkgRoot "installed\$triplet\include\openssl\opensslv.h"
if (Test-Path $opensslInclude) {
    $versionLine = Get-Content $opensslInclude | Where-Object { $_ -match "OPENSSL_VERSION_TEXT" } | Select-Object -First 1
    if ($versionLine) {
        Write-Host "   OpenSSL version: $($versionLine -replace '.*"([^"]+)".*', '$1')"
    }
}

# -----------------------------------------------------------------------------
# Step 3: P4API SDK
# -----------------------------------------------------------------------------

Write-Step "Checking P4API SDK at $P4ApiRoot"

if (-not $Force -and (Test-P4ApiValid -Path $P4ApiRoot)) {
    Write-Skip "P4API already installed and valid"
}
else {
    if ([string]::IsNullOrWhiteSpace($P4ApiUri)) {
        Write-Host ""
        Write-Host "   P4API not found and no -P4ApiUri provided." -ForegroundColor Yellow
        Write-Host "   Download the P4API SDK (vs2022_static_openssl1.1.1 variant) from:" -ForegroundColor Yellow
        Write-Host "   https://www.perforce.com/downloads/helix-core-c/c++-api" -ForegroundColor White
        Write-Host ""
        Write-Host "   Then re-run:" -ForegroundColor Yellow
        Write-Host "   .\setup.ps1 -P4ApiUri `"<path-or-url-to-p4api-archive>`"" -ForegroundColor White
        Write-Host ""
        throw "P4API URI required for initial setup"
    }
    
    # Create cache directory
    $cacheDir = Split-Path $P4ApiRoot -Parent
    if (-not (Test-Path $cacheDir)) {
        New-Item -ItemType Directory -Path $cacheDir -Force | Out-Null
    }
    
    # Download or use local archive
    $tempDir = Join-Path ([System.IO.Path]::GetTempPath()) "ugs-p4api-download"
    if (Test-Path $tempDir) { Remove-Item $tempDir -Recurse -Force }
    New-Item -ItemType Directory -Path $tempDir | Out-Null
    
    $archivePath = ""
    if ($P4ApiUri -match "^https?://") {
        $archiveName = [System.IO.Path]::GetFileName(([Uri]$P4ApiUri).AbsolutePath)
        $archivePath = Join-Path $tempDir $archiveName
        Write-Host "   Downloading P4API from $P4ApiUri..."
        Invoke-WebRequest -Uri $P4ApiUri -OutFile $archivePath
    }
    else {
        $archivePath = (Resolve-Path $P4ApiUri).Path
        Write-Host "   Using local archive: $archivePath"
    }
    
    # Verify SHA256 if provided
    if (-not [string]::IsNullOrWhiteSpace($P4ApiSha256)) {
        $actual = (Get-FileHash -Algorithm SHA256 -Path $archivePath).Hash
        if (-not $actual.Equals($P4ApiSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw "SHA256 mismatch. Expected '$P4ApiSha256' but got '$actual'."
        }
        Write-Host "   SHA256 verified."
    }
    
    # Extract
    $extractRoot = Join-Path $tempDir "extract"
    New-Item -ItemType Directory -Path $extractRoot | Out-Null
    
    $kind = Get-ArchiveKind -Path $archivePath
    Write-Host "   Extracting archive ($kind)..."
    
    if ($kind -eq "zip") {
        Expand-Archive -Path $archivePath -DestinationPath $extractRoot -Force
    }
    else {
        tar -xzf $archivePath -C $extractRoot
    }
    
    # Find P4API root (may be nested in a folder)
    $candidates = @(Get-ChildItem $extractRoot -Directory)
    $sourceRoot = $extractRoot
    if ($candidates.Count -eq 1 -and (Test-Path (Join-Path $candidates[0].FullName "include"))) {
        $sourceRoot = $candidates[0].FullName
    }
    
    # Remove old and copy new
    if (Test-Path $P4ApiRoot) {
        Remove-Item $P4ApiRoot -Recurse -Force
    }
    
    Move-Item -Path $sourceRoot -Destination $P4ApiRoot
    
    # Cleanup temp
    Remove-Item $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    
    Write-Success "P4API extracted to $P4ApiRoot"
}

# -----------------------------------------------------------------------------
# Step 4: Perforce HTML Documentation
# -----------------------------------------------------------------------------

Write-Step "Downloading Perforce documentation to $tmpRoot"

if (-not (Test-Path $tmpRoot)) {
    New-Item -ItemType Directory -Path $tmpRoot -Force | Out-Null
}

foreach ($doc in $perforceDocs) {
    $docName = [string]$doc.Name
    $docUri = [string]$doc.Uri
    $docDestination = [string]$doc.Destination
    $existingEntries = @()

    if (Test-Path $docDestination) {
        $existingEntries = @(Get-ChildItem -Path $docDestination -Force -ErrorAction SilentlyContinue)
    }

    if (-not $Force -and $existingEntries.Count -gt 0) {
        Write-Skip "$docName docs already extracted"
        continue
    }

    $tempDocDir = Join-Path ([System.IO.Path]::GetTempPath()) ("ugs-doc-" + $docName)
    if (Test-Path $tempDocDir) {
        Remove-Item $tempDocDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $tempDocDir | Out-Null

    $archivePath = Join-Path $tempDocDir ($docName + ".zip")
    Write-Host "   Downloading $docName from $docUri..."
    Invoke-WebRequest -Uri $docUri -OutFile $archivePath

    if (Test-Path $docDestination) {
        Remove-Item $docDestination -Recurse -Force
    }
    New-Item -ItemType Directory -Path $docDestination -Force | Out-Null

    Write-Host "   Extracting $docName..."
    Expand-Archive -Path $archivePath -DestinationPath $docDestination -Force

    Remove-Item $tempDocDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-Success "Extracted $docName docs to $docDestination"
}

# -----------------------------------------------------------------------------
# Step 5: Copy OpenSSL Runtime DLLs to native/ folder
# -----------------------------------------------------------------------------

Write-Step "Copying OpenSSL runtime DLLs to native folder"

$nativeDir = $PSScriptRoot
$vcpkgBinDir = Join-Path $VcpkgRoot "installed\$triplet\bin"

$opensslDlls = @(
    "libssl-1_1-x64.dll",
    "libcrypto-1_1-x64.dll"
)

foreach ($dll in $opensslDlls) {
    $src = Join-Path $vcpkgBinDir $dll
    $dst = Join-Path $nativeDir $dll
    
    if (-not (Test-Path $src)) {
        throw "OpenSSL DLL not found: $src"
    }
    
    if (-not $Force -and (Test-Path $dst)) {
        $srcHash = (Get-FileHash $src -Algorithm MD5).Hash
        $dstHash = (Get-FileHash $dst -Algorithm MD5).Hash
        if ($srcHash -eq $dstHash) {
            Write-Skip "$dll already up to date"
            continue
        }
    }
    
    Copy-Item -Path $src -Destination $dst -Force
    Write-Success "Copied $dll"
}

# -----------------------------------------------------------------------------
# Summary
# -----------------------------------------------------------------------------

Write-Host ""
Write-Host "=" * 60 -ForegroundColor Green
Write-Host " Setup Complete!" -ForegroundColor Green
Write-Host "=" * 60 -ForegroundColor Green
Write-Host ""
Write-Host "Dependencies installed:" -ForegroundColor White
Write-Host "  vcpkg:  $VcpkgRoot" -ForegroundColor Gray
Write-Host "  P4API:  $P4ApiRoot" -ForegroundColor Gray
Write-Host "  Perforce Docs (release $PerforceReleaseVersion):" -ForegroundColor Gray
Write-Host "    $tmpRoot\swarm_html" -ForegroundColor Gray
Write-Host "    $tmpRoot\p4v_html" -ForegroundColor Gray
Write-Host "  OpenSSL DLLs: $nativeDir" -ForegroundColor Gray
Write-Host ""
Write-Host "Next step: Run the native build" -ForegroundColor White
Write-Host "  .\build.ps1" -ForegroundColor Cyan
Write-Host ""
