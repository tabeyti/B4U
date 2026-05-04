param(
    [Parameter(Mandatory = $true)]
    [string]$Uri,

    [string]$Destination = "native/p4api",

    [string]$Sha256 = "",

    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-ExtensionKind {
    param([string]$Path)

    $lower = $Path.ToLowerInvariant()
    if ($lower.EndsWith(".zip")) { return "zip" }
    if ($lower.EndsWith(".tar.gz") -or $lower.EndsWith(".tgz")) { return "tgz" }
    throw "Unsupported archive type for '$Path'. Expected .zip, .tar.gz, or .tgz."
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$destinationPath = Join-Path $repoRoot $Destination
$archiveName = [System.IO.Path]::GetFileName(([Uri]$Uri).AbsolutePath)
if ([string]::IsNullOrWhiteSpace($archiveName)) {
    throw "Could not determine archive file name from URI: $Uri"
}

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) "p4p-p4api-download"
$archivePath = Join-Path $tempDir $archiveName
$extractRoot = Join-Path $tempDir "extract"

if (Test-Path $destinationPath) {
    if (-not $Force) {
        throw "Destination '$destinationPath' already exists. Use -Force to overwrite."
    }
    Remove-Item $destinationPath -Recurse -Force
}

if (Test-Path $tempDir) {
    Remove-Item $tempDir -Recurse -Force
}
New-Item -ItemType Directory -Path $tempDir | Out-Null
New-Item -ItemType Directory -Path $extractRoot | Out-Null

Write-Host "Downloading P4API package from $Uri ..."
Invoke-WebRequest -Uri $Uri -OutFile $archivePath

if (-not [string]::IsNullOrWhiteSpace($Sha256)) {
    $actual = (Get-FileHash -Algorithm SHA256 -Path $archivePath).Hash
    if (-not $actual.Equals($Sha256, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "SHA256 mismatch. Expected '$Sha256' but got '$actual'."
    }
    Write-Host "SHA256 verified."
}

$kind = Get-ExtensionKind -Path $archivePath
Write-Host "Extracting archive ($kind) ..."

if ($kind -eq "zip") {
    Expand-Archive -Path $archivePath -DestinationPath $extractRoot -Force
}
else {
    tar -xzf $archivePath -C $extractRoot
}

$candidates = Get-ChildItem $extractRoot -Directory
if ($candidates.Count -eq 1 -and (Test-Path (Join-Path $candidates[0].FullName "include"))) {
    Move-Item -Path $candidates[0].FullName -Destination $destinationPath
}
else {
    New-Item -ItemType Directory -Path $destinationPath | Out-Null
    Copy-Item -Path (Join-Path $extractRoot "*") -Destination $destinationPath -Recurse -Force
}

Write-Host "P4API extracted to: $destinationPath"
Write-Host "Next step: run native/build.bat"
