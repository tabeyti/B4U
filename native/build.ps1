<#
.SYNOPSIS
    Builds the native Perforce bridge DLL.

.DESCRIPTION
    Compiles perforce_native.dll using the P4API SDK and vcpkg dependencies.
    This script locates Visual Studio, sets up the build environment, and
    invokes cl.exe with the correct paths.

    Prerequisites:
    - Run setup.ps1 first to install dependencies
    - Visual Studio 2022 with C++ workload

.PARAMETER VcpkgRoot
    Path to vcpkg installation. Defaults to $env:USERPROFILE\vcpkg.

.PARAMETER P4ApiRoot
    Path to P4API SDK. Defaults to $env:USERPROFILE\.ugs-native\p4api-3148719-ssl35.

.PARAMETER OpenSslRoot
    Use the x64 OpenSSL import libraries here and the SDK's curl and SQLite libraries instead of vcpkg.

.PARAMETER Configuration
    Build configuration: Debug, Checked, or Release. Defaults to Release.

.EXAMPLE
    .\build.ps1

.EXAMPLE
    .\build.ps1 -Configuration Debug

.EXAMPLE
    .\build.ps1 -Configuration Checked
#>

param(
    [string]$VcpkgRoot = "$env:USERPROFILE\vcpkg",
    [string]$P4ApiRoot = "$env:USERPROFILE\.ugs-native\p4api-3148719-ssl35",
    [string]$OpenSslRoot,
    [ValidateSet("Debug", "Checked", "Release")]
    [string]$Configuration = "Release"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot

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

function Find-VsWhere {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) { return $vswhere }
    
    $vswhere = "$env:ProgramFiles\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) { return $vswhere }
    
    return $null
}

function Find-VcVars64 {
    $vswhere = Find-VsWhere
    
    if ($vswhere) {
        $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2>$null
        if ($vsPath) {
            $vcvars = Join-Path $vsPath "VC\Auxiliary\Build\vcvars64.bat"
            if (Test-Path $vcvars) { return $vcvars }
        }
    }
    
    # Fallback to known paths
    $editions = @("Professional", "Community", "Enterprise", "BuildTools")
    foreach ($edition in $editions) {
        $vcvars = "C:\Program Files\Microsoft Visual Studio\2022\$edition\VC\Auxiliary\Build\vcvars64.bat"
        if (Test-Path $vcvars) { return $vcvars }
    }
    
    return $null
}

# -----------------------------------------------------------------------------
# Validation
# -----------------------------------------------------------------------------

Write-Step "Validating prerequisites"

# Check P4API
if (-not (Test-Path (Join-Path $P4ApiRoot "include\p4\clientapi.h"))) {
    throw "P4API not found at '$P4ApiRoot'. Run setup.ps1 first."
}
Write-Success "P4API found at $P4ApiRoot"

if ($OpenSslRoot) {
    $dependencyRoot = $OpenSslRoot
} else {
    $dependencyRoot = Join-Path $VcpkgRoot "installed\x64-windows-static"
}
if (-not (Test-Path (Join-Path $dependencyRoot "lib\libssl.lib"))) {
    throw "OpenSSL import libraries not found at '$dependencyRoot'."
}

# Check Visual Studio
$vcvars64 = Find-VcVars64
if (-not $vcvars64) {
    throw "Visual Studio 2022 with C++ workload not found. Install from https://visualstudio.microsoft.com/"
}
Write-Success "Visual Studio found: $vcvars64"

# Check source files
$sourceFiles = @(
    "perforce_native.cpp",
    "perforce_native_shared.cpp",
    "json_user.cpp",
    "native_logging.cpp",
    "single_connection.cpp",
    "ticket_utils.cpp",
    "pool.cpp"
)

foreach ($src in $sourceFiles) {
    $srcPath = Join-Path $scriptDir $src
    if (-not (Test-Path $srcPath)) {
        throw "Source file not found: $srcPath"
    }
}
Write-Success "All source files present"

# -----------------------------------------------------------------------------
# Build
# -----------------------------------------------------------------------------

Write-Step "Building perforce_native.dll ($Configuration)"

$p4Lib = Join-Path $P4ApiRoot "lib"

# Build compiler arguments
$clArgs = @(
    "/std:c++17",
    "/EHsc",
    "/MT",
    "/LD"
)

# Keep local debug symbols out of the pinned release build.
if ($OpenSslRoot -and $Configuration -eq "Release") { $clArgs += "/Brepro" } else { $clArgs += "/Zi" }

if ($Configuration -eq "Debug") {
    $clArgs += "/Od"
    $clArgs += "/D_DEBUG"
}
elseif ($Configuration -eq "Checked") {
    $clArgs += "/Od"
    $clArgs += "/Ob0"
    $clArgs += "/Zo"
    $clArgs += "/DNDEBUG"
    $clArgs += "/DB4U_NATIVE_CHECKED=1"
    $clArgs += "/D_ITERATOR_DEBUG_LEVEL=0"
    $clArgs += "/D_HAS_ITERATOR_DEBUGGING=0"
}
else {
    $clArgs += "/O2"
    $clArgs += "/DNDEBUG"
}

# Source files
foreach ($src in $sourceFiles) {
    $clArgs += $src
}

# Include paths
$clArgs += "/I `"$(Join-Path $P4ApiRoot 'include')`""
$clArgs += "/I `"$(Join-Path $dependencyRoot 'include')`""

# P4API libraries
$clArgs += "`"$(Join-Path $p4Lib 'libclient.lib')`""
$clArgs += "`"$(Join-Path $p4Lib 'librpc.lib')`""
$clArgs += "`"$(Join-Path $p4Lib 'libsupp.lib')`""
$clArgs += "`"$(Join-Path $p4Lib 'libp4api.lib')`""

# OpenSSL and supporting libraries
$clArgs += "`"$(Join-Path $dependencyRoot 'lib\libssl.lib')`""
$clArgs += "`"$(Join-Path $dependencyRoot 'lib\libcrypto.lib')`""
if ($OpenSslRoot) {
    $clArgs += "`"$(Join-Path $p4Lib 'libp4script_curl.lib')`""
    $clArgs += "`"$(Join-Path $p4Lib 'libp4script_sqlite.lib')`""
} else {
    $clArgs += "`"$(Join-Path $dependencyRoot 'lib\libcurl.lib')`""
    $clArgs += "`"$(Join-Path $dependencyRoot 'lib\sqlite3.lib')`""
}

# Windows system libraries
$sysLibs = @(
    "ws2_32.lib",
    "advapi32.lib",
    "crypt32.lib",
    "iphlpapi.lib",
    "bcrypt.lib",
    "user32.lib",
    "shell32.lib",
    "ole32.lib",
    "dbghelp.lib"
)
$clArgs += $sysLibs

# Linker options
$clArgs += "/link"
$clArgs += "/machine:x64"
if ($OpenSslRoot -and $Configuration -eq "Release") {
    $clArgs += "/Brepro", "/INCREMENTAL:NO"
}
$clArgs += "/out:`"$(Join-Path $scriptDir 'perforce_native.dll')`""

# Create a temporary batch file to run cl.exe with vcvars environment
$tempBat = Join-Path ([System.IO.Path]::GetTempPath()) "ugs-native-build-$([Guid]::NewGuid().ToString('N')).bat"

$batContent = @"
@echo off
call "$vcvars64"
if errorlevel 1 exit /b %errorlevel%

cd /d "$scriptDir"

cl $($clArgs -join ' ')
exit /b %errorlevel%
"@

Set-Content -Path $tempBat -Value $batContent -Encoding ASCII

try {
    Write-Host "   Invoking cl.exe..."
    & cmd.exe /c "`"$tempBat`""
    $exitCode = $LASTEXITCODE
    
    if ($exitCode -ne 0) {
        throw "Build failed with exit code $exitCode"
    }
}
finally {
    Remove-Item $tempBat -Force -ErrorAction SilentlyContinue
}

# Verify output
$dllPath = Join-Path $scriptDir "perforce_native.dll"
$pdbPath = Join-Path $scriptDir "perforce_native.pdb"

if (-not (Test-Path $dllPath)) {
    throw "Build completed but perforce_native.dll not found"
}

Write-Success "perforce_native.dll built successfully"

# -----------------------------------------------------------------------------
# Summary
# -----------------------------------------------------------------------------

Write-Host ""
Write-Host "=" * 60 -ForegroundColor Green
Write-Host " Build Complete!" -ForegroundColor Green
Write-Host "=" * 60 -ForegroundColor Green
Write-Host ""
Write-Host "Output files:" -ForegroundColor White

$dllInfo = Get-Item $dllPath
Write-Host "  $dllPath" -ForegroundColor Gray
Write-Host "    Size: $([math]::Round($dllInfo.Length / 1KB, 1)) KB" -ForegroundColor DarkGray

if (Test-Path $pdbPath) {
    $pdbInfo = Get-Item $pdbPath
    Write-Host "  $pdbPath" -ForegroundColor Gray
    Write-Host "    Size: $([math]::Round($pdbInfo.Length / 1KB, 1)) KB" -ForegroundColor DarkGray
}

Write-Host ""
Write-Host "The native bridge is ready. Run 'dotnet build' to build B4U." -ForegroundColor White
Write-Host ""
