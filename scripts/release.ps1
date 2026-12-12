param(
    [Parameter(Mandatory = $true)]
    [string] $Version,

    [ValidateSet("win-x64")]
    [string] $RuntimeIdentifier = "win-x64",

    [string] $Ref = "main",

    [switch] $Prerelease,

    [switch] $PublishImmediately,

    [switch] $PackageOnly
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

function Get-GitHubCliCommand {
    $command = Get-Command gh -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $candidatePaths = @()
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidatePaths += Join-Path $env:ProgramFiles "GitHub CLI\gh.exe"
    }
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidatePaths += Join-Path ${env:ProgramFiles(x86)} "GitHub CLI\gh.exe"
    }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidatePaths += Join-Path $env:LOCALAPPDATA "Programs\GitHub CLI\gh.exe"
    }

    foreach ($candidatePath in $candidatePaths) {
        if (-not [string]::IsNullOrWhiteSpace($candidatePath) -and (Test-Path -LiteralPath $candidatePath)) {
            return $candidatePath
        }
    }

    return $null
}

function Test-IsWindows {
    if ($PSVersionTable.PSEdition -eq "Desktop") {
        return $true
    }

    return [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
        [System.Runtime.InteropServices.OSPlatform]::Windows
    )
}

function Install-GitHubCli {
    if (-not (Test-IsWindows)) {
        throw "GitHub CLI is required. Install gh for this platform from https://cli.github.com/ and rerun this script."
    }

    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if ($winget) {
        Write-Host "GitHub CLI was not found. Installing with winget..." -ForegroundColor Cyan
        & $winget.Source install --id GitHub.cli --exact --source winget --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -eq 0) {
            return
        }

        Write-Warning "winget failed to install GitHub CLI with exit code $LASTEXITCODE."
    }

    $choco = Get-Command choco -ErrorAction SilentlyContinue
    if ($choco) {
        Write-Host "Installing GitHub CLI with Chocolatey..." -ForegroundColor Cyan
        & $choco.Source install gh -y
        if ($LASTEXITCODE -eq 0) {
            return
        }

        Write-Warning "Chocolatey failed to install GitHub CLI with exit code $LASTEXITCODE."
    }

    throw "GitHub CLI could not be installed automatically. Install gh from https://cli.github.com/ and rerun this script."
}

if ($Version.StartsWith("v", [System.StringComparison]::OrdinalIgnoreCase)) {
    $Version = $Version.Substring(1)
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version must be numeric SemVer without prerelease labels, such as 1.0.0."
}

if ($PackageOnly -and ($PublishImmediately -or $Prerelease)) {
    throw "PackageOnly cannot be combined with PublishImmediately or Prerelease."
}

$gh = Get-GitHubCliCommand
if (-not $gh) {
    Install-GitHubCli
    $gh = Get-GitHubCliCommand
}

if (-not $gh) {
    throw "GitHub CLI installation completed, but gh.exe was not found on PATH or in common install locations. Open a new shell or install gh manually."
}

& $gh auth status | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "GitHub CLI is not authenticated. Run 'gh auth login' and retry."
}

$draft = -not $PublishImmediately.IsPresent

$arguments = @(
    "workflow", "run", "release.yml",
    "--ref", $Ref,
    "-f", "version=$Version",
    "-f", "runtime_identifier=$RuntimeIdentifier",
    "-f", "draft=$($draft.ToString().ToLowerInvariant())",
    "-f", "prerelease=$($Prerelease.IsPresent.ToString().ToLowerInvariant())",
    "-f", "package_only=$($PackageOnly.IsPresent.ToString().ToLowerInvariant())"
)

Write-Host "Triggering B4U release workflow..." -ForegroundColor Cyan
Write-Host "Version: v$Version" -ForegroundColor Cyan
Write-Host "Runtime: $RuntimeIdentifier" -ForegroundColor Cyan
Write-Host "Package: single file" -ForegroundColor Cyan
$releaseMode = if ($PackageOnly) { "Workflow artifact only" } elseif ($draft) { "Draft release" } else { "Publish immediately" }
Write-Host "Mode:    $releaseMode" -ForegroundColor Cyan

& $gh @arguments
if ($LASTEXITCODE -ne 0) {
    throw "gh workflow run failed with exit code $LASTEXITCODE."
}

Write-Host "Release workflow queued." -ForegroundColor Green
Write-Host "Track it with: gh run list --workflow release.yml --limit 5" -ForegroundColor Green
