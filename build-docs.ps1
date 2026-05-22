# Build B4U documentation with DocFX
# Usage: .\build-docs.ps1

$ErrorActionPreference = "Stop"

function Invoke-Step {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Description,
        [Parameter(Mandatory = $true)]
        [scriptblock]$Action
    )

    Write-Host $Description -ForegroundColor Yellow
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Description failed with exit code $LASTEXITCODE."
    }
}

function Clear-BadProxyEnv {
    $proxyVars = @("ALL_PROXY", "HTTP_PROXY", "HTTPS_PROXY", "GIT_HTTP_PROXY", "GIT_HTTPS_PROXY")
    foreach ($name in $proxyVars) {
        $value = [Environment]::GetEnvironmentVariable($name)
        if ($null -ne $value -and $value -match "127\.0\.0\.1:9") {
            [Environment]::SetEnvironmentVariable($name, $null)
            Set-Item -Path "Env:$name" -Value ""
            Write-Host "Cleared invalid proxy variable: $name=$value" -ForegroundColor DarkYellow
        }
    }
}

Write-Host "Building B4U documentation..." -ForegroundColor Cyan
Clear-BadProxyEnv

# In agent/runtime contexts the default LOCALAPPDATA can be read-only.
# Avalonia build services writes telemetry logs there during build.
$localAppDataOverride = Join-Path $PSScriptRoot ".localappdata"
if (-not (Test-Path $localAppDataOverride)) {
    New-Item -ItemType Directory -Path $localAppDataOverride | Out-Null
}
$env:LOCALAPPDATA = $localAppDataOverride

# Restore dotnet tools (includes docfx)
Invoke-Step "Restoring .NET tools..." { dotnet tool restore }

# Build the solution first (required for API docs generation)
Invoke-Step "Building solution..." { dotnet build -c Release -p:UsedAvaloniaProducts= }

# Run DocFX
Invoke-Step "Running DocFX..." { dotnet docfx docfx/docfx.json }

Write-Host "Documentation built successfully!" -ForegroundColor Green
Write-Host "Output: _site/" -ForegroundColor Gray
