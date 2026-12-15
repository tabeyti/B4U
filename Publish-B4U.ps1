param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64",
    [string]$ReleaseVersion = "",
    [string]$OutputRoot = "",
    [string]$OutputName = "",
    [switch]$SingleFile,
    [switch]$Zip,
    [switch]$NoBuild,
    [switch]$NoDocsBuild,
    [switch]$Restore,
    [switch]$KeepProxy,
    [string]$ArtifactsPath = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-RequiredNativeFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Rid
    )

    if ($Rid.StartsWith("win-", [System.StringComparison]::OrdinalIgnoreCase)) {
        return @(
            "perforce_native.dll",
            "libcrypto-1_1-x64.dll",
            "libssl-1_1-x64.dll"
        )
    }

    if ($Rid.StartsWith("linux-", [System.StringComparison]::OrdinalIgnoreCase)) {
        return @("libperforce_native.so")
    }

    if ($Rid.StartsWith("osx-", [System.StringComparison]::OrdinalIgnoreCase) -or
        $Rid.StartsWith("macos-", [System.StringComparison]::OrdinalIgnoreCase)) {
        return @("libperforce_native.dylib")
    }

    throw "Unsupported runtime identifier '$Rid' for native dependency validation."
}

$repoRoot = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }
$projectPath = Join-Path $repoRoot "B4U\B4U.csproj"
$nativeSourceDir = Join-Path $repoRoot "native"

if (-not (Test-Path $projectPath)) {
    throw "Could not find project file at '$projectPath'."
}

$publishMode = if ($SingleFile) { "singlefile" } else { "multifile" }
$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
$releaseRoot = if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    Join-Path $repoRoot "artifacts\releases"
}
else {
    if ([System.IO.Path]::IsPathRooted($OutputRoot)) { $OutputRoot } else { Join-Path $repoRoot $OutputRoot }
}
$artifactName = if ([string]::IsNullOrWhiteSpace($OutputName)) {
    "B4U-$RuntimeIdentifier-$Configuration-$publishMode-$stamp"
}
else {
    $OutputName
}
$outputDir = Join-Path $releaseRoot $artifactName
$nativePublishDir = Join-Path $outputDir "Native"
$requiredNativeFiles = Get-RequiredNativeFiles -Rid $RuntimeIdentifier

New-Item -Path $outputDir -ItemType Directory -Force | Out-Null

$env:DOTNET_CLI_HOME = Join-Path $repoRoot ".dotnet-home"
$env:AVALONIA_TELEMETRY_OPTOUT = "1"
if (-not $KeepProxy) {
    $env:HTTP_PROXY = ""
    $env:HTTPS_PROXY = ""
    $env:ALL_PROXY = ""
    $env:GIT_HTTP_PROXY = ""
    $env:GIT_HTTPS_PROXY = ""
    $env:NO_PROXY = ""
    $env:http_proxy = ""
    $env:https_proxy = ""
    $env:all_proxy = ""
    $env:git_http_proxy = ""
    $env:git_https_proxy = ""
}

if ($NoDocsBuild) {
    Write-Host "-NoDocsBuild is retained for compatibility; application publishes no longer bundle documentation." -ForegroundColor DarkYellow
}

function Test-RestoreTargetExists {
    param(
        [Parameter(Mandatory = $true)]
        [string]$AssetsPath,
        [Parameter(Mandatory = $true)]
        [string]$TargetFramework,
        [Parameter(Mandatory = $true)]
        [string]$Rid
    )

    if (-not (Test-Path -LiteralPath $AssetsPath)) {
        return $false
    }

    try {
        $assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
        $targetKey = "$TargetFramework/$Rid"
        return $null -ne $assets.targets.$targetKey
    }
    catch {
        return $false
    }
}

$artifactArgs = @()
$publishProperties = @(
    "-p:UsedAvaloniaProducts=",
    "-p:PublishSingleFile=$($SingleFile.IsPresent.ToString().ToLowerInvariant())",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:PublishTrimmed=false"
)
$assetsFilePath = Join-Path $repoRoot "B4U\obj\project.assets.json"
if (-not [string]::IsNullOrWhiteSpace($ArtifactsPath)) {
    if (-not [System.IO.Path]::IsPathRooted($ArtifactsPath)) {
        $ArtifactsPath = Join-Path $repoRoot $ArtifactsPath
    }
    $artifactArgs = @("--artifacts-path", $ArtifactsPath)
    $assetsFilePath = Join-Path $ArtifactsPath "obj\B4U\project.assets.json"
}
$hasRidAssets = Test-RestoreTargetExists -AssetsPath $assetsFilePath -TargetFramework "net11.0" -Rid $RuntimeIdentifier
$shouldRunRestore = $Restore -or (-not $NoBuild -and -not $hasRidAssets)

if ($shouldRunRestore) {
    Write-Host "Restoring B4U for runtime '$RuntimeIdentifier'..." -ForegroundColor Cyan
    $restoreArgs = @(
        "restore", $projectPath,
        "--disable-build-servers",
        "-m:1",
        "-p:Configuration=$Configuration",
        "-p:SelfContained=true",
        "-r", $RuntimeIdentifier
    ) + $artifactArgs + $publishProperties
    Write-Host "dotnet $($restoreArgs -join ' ')" -ForegroundColor DarkGray
    & dotnet @restoreArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed with exit code $LASTEXITCODE."
    }
}

$publishArgs = @(
    "publish", $projectPath,
    "-c", $Configuration,
    "-r", $RuntimeIdentifier,
    "--self-contained", "true",
    "--disable-build-servers",
    "--no-restore",
    "-m:1",
    "-o", $outputDir
) + $artifactArgs + $publishProperties

if (-not [string]::IsNullOrWhiteSpace($ReleaseVersion)) {
    $publishArgs += @(
        "-p:Version=$ReleaseVersion",
        "-p:FileVersion=$ReleaseVersion",
        "-p:AssemblyVersion=$ReleaseVersion",
        "-p:InformationalVersion=$ReleaseVersion"
    )
}

if ($NoBuild) {
    $publishArgs += "--no-build"
}

Write-Host "Publishing B4U -> $outputDir" -ForegroundColor Cyan
Write-Host "dotnet $($publishArgs -join ' ')" -ForegroundColor DarkGray
& dotnet @publishArgs

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exePath = Join-Path $outputDir "B4U.exe"
if (-not (Test-Path $exePath)) {
    throw "Publish succeeded but B4U.exe was not found in '$outputDir'."
}

if ($RuntimeIdentifier.StartsWith("win-", [System.StringComparison]::OrdinalIgnoreCase)) {
    $notificationProvider = Join-Path $outputDir "Platform\Windows\B4U.Platform.Windows.dll"
    if (-not (Test-Path -LiteralPath $notificationProvider -PathType Leaf)) {
        throw "The Windows notification provider is missing from '$outputDir'."
    }
}

if (-not (Test-Path $nativeSourceDir)) {
    throw "Native source directory not found: '$nativeSourceDir'. Run native setup/build first."
}

New-Item -Path $nativePublishDir -ItemType Directory -Force | Out-Null

foreach ($file in $requiredNativeFiles) {
    $sourcePath = Join-Path $nativeSourceDir $file
    $destinationPath = Join-Path $nativePublishDir $file

    if (-not (Test-Path $sourcePath)) {
        throw "Required native dependency is missing: '$sourcePath'."
    }

    Copy-Item -LiteralPath $sourcePath -Destination $destinationPath -Force
}

Write-Host "Validated native dependencies in: $nativePublishDir" -ForegroundColor Green

foreach ($notice in "LICENSE", "THIRD_PARTY_NOTICES.md") {
    Copy-Item -LiteralPath (Join-Path $repoRoot $notice) -Destination $outputDir -Force
}
Copy-Item -LiteralPath (Join-Path $repoRoot "third-party-licenses") -Destination $outputDir -Recurse -Force

if ($RuntimeIdentifier -eq "win-x64" -and $Zip) {
    & (Join-Path $repoRoot 'scripts/windows-runtime.ps1') -Root $outputDir -VerifyOnly
}

$zipPath = "$outputDir.zip"
if ($Zip) {
    if (Test-Path $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }

    # Keep symbols in the build directory for debugging, outside the public ZIP.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $prefix = (Resolve-Path -LiteralPath $outputDir).Path.Length + 1
        foreach ($file in Get-ChildItem -LiteralPath $outputDir -File -Recurse) {
            if ($file.Extension -eq '.pdb') { continue }
            $entry = $file.FullName.Substring($prefix).Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry) | Out-Null
        }
    }
    finally { $archive.Dispose() }
    Write-Host "Created archive: $zipPath" -ForegroundColor Green
    $checksum = Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath
    $checksumPath = "$zipPath.sha256"
    Set-Content -LiteralPath $checksumPath -Value "$($checksum.Hash.ToLowerInvariant())  $(Split-Path -Leaf $zipPath)" -NoNewline
    Write-Host "Created checksum: $checksumPath" -ForegroundColor Green
}

Write-Host "Publish complete." -ForegroundColor Green
Write-Host "Output: $outputDir" -ForegroundColor Green
