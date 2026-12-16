param(
    [ValidateSet("Restore", "Build", "Test", "Run")]
    [string] $Task = "Build",

    [ValidateSet("Solution", "App", "Tests")]
    [string] $Project = "Solution",

    [string] $Configuration = "Debug",

    [string] $ArtifactsPath = ".scratch",

    [string] $Filter = "Category!=Functional",

    [int] $BlameHangTimeoutSeconds = 60,

    [int] $RunSmokeSeconds = 0,

    [switch] $NoBuild
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$env:DOTNET_CLI_HOME = Join-Path $repoRoot ".dotnet-home"
$env:AVALONIA_TELEMETRY_OPTOUT = "1"

function Get-ProjectPath {
    param([string] $SelectedProject)

    switch ($SelectedProject) {
        "Solution" { return "B4U.slnx" }
        "App" { return "src\B4U\B4U.csproj" }
        "Tests" { return "src\B4U.Tests\B4U.Tests.csproj" }
        default { throw "Unknown project '$SelectedProject'." }
    }
}

function Invoke-DotNet {
    param([string[]] $Arguments)

    Write-Host "dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet exited with code $LASTEXITCODE."
    }
}

function Stop-TestProcesses {
    $processes = Get-Process testhost,vstest.console,B4U.Tests -ErrorAction SilentlyContinue

    foreach ($process in $processes) {
        try {
            Write-Host "Stopping possible stale test process $($process.ProcessName) ($($process.Id))"
            Stop-Process -Id $process.Id -Force -ErrorAction Stop
        }
        catch {
            Write-Warning "Could not stop process $($process.Id): $($_.Exception.Message)"
        }
    }
}

function Invoke-Restore {
    param([string] $SelectedProject)

    Invoke-DotNet @(
        "restore", (Get-ProjectPath $SelectedProject),
        "-nologo",
        "-m:1",
        "--disable-build-servers",
        "--artifacts-path", $ArtifactsPath,
        "-p:UsedAvaloniaProducts="
    )
}

function Invoke-Build {
    param(
        [string] $SelectedProject,
        [bool] $NoRestore = $false
    )

    $arguments = @(
        "build", (Get-ProjectPath $SelectedProject),
        "-nologo",
        "-c", $Configuration,
        "-m:1",
        "--disable-build-servers",
        "--artifacts-path", $ArtifactsPath,
        "-p:UsedAvaloniaProducts="
    )

    if ($NoRestore) {
        $arguments += "--no-restore"
    }

    Invoke-DotNet $arguments
}

function Invoke-Test {
    Stop-TestProcesses
    if (-not $NoBuild) {
        Invoke-Restore "Tests"
    }

    $arguments = @(
        "test", (Get-ProjectPath "Tests"),
        "-nologo",
        "-c", $Configuration,
        "--no-restore",
        "-m:1",
        "--disable-build-servers",
        "--artifacts-path", $ArtifactsPath,
        "-p:UsedAvaloniaProducts=",
        "--blame-hang",
        "--blame-hang-timeout", "$($BlameHangTimeoutSeconds)s"
    )

    if (-not [string]::IsNullOrWhiteSpace($Filter)) {
        $arguments += @("--filter", $Filter)
    }

    if ($NoBuild) {
        $arguments += "--no-build"
    }

    try {
        Invoke-DotNet $arguments
    }
    finally {
        Stop-TestProcesses
    }
}

function Invoke-Run {
    Invoke-Restore "App"
    Invoke-Build "App" $true

    $appDll = Join-Path $repoRoot "$ArtifactsPath\bin\B4U\$($Configuration.ToLowerInvariant())\B4U.dll"
    if (-not (Test-Path $appDll)) {
        throw "Built app assembly was not found at '$appDll'."
    }

    if ($RunSmokeSeconds -gt 0) {
        Write-Host "dotnet $appDll"
        $process = Start-Process dotnet -ArgumentList @($appDll) -PassThru -WindowStyle Hidden
        try {
            if ($process.WaitForExit($RunSmokeSeconds * 1000)) {
                if ($process.ExitCode -ne 0) {
                    throw "App exited during smoke run with code $($process.ExitCode)."
                }
            }
            else {
                Write-Host "Smoke run reached $RunSmokeSeconds seconds; stopping app process $($process.Id)."
                Stop-Process -Id $process.Id -Force
            }
        }
        finally {
            $process.Dispose()
        }

        return
    }

    Invoke-DotNet @($appDll)
}

switch ($Task) {
    "Restore" { Invoke-Restore $Project }
    "Build" {
        Invoke-Restore $Project
        Invoke-Build $Project $true
    }
    "Test" { Invoke-Test }
    "Run" { Invoke-Run }
}
