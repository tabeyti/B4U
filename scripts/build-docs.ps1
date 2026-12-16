# Build the B4U Astro documentation site.
# Usage: .\scripts\build-docs.ps1

$ErrorActionPreference = "Stop"

Push-Location (Join-Path (Split-Path -Parent $PSScriptRoot) "docs")
try {
    if (-not (Test-Path "node_modules")) {
        Write-Host "Installing docs dependencies..." -ForegroundColor Cyan
        npm ci
        if ($LASTEXITCODE -ne 0) {
            throw "npm ci failed with exit code $LASTEXITCODE."
        }
    }

    Write-Host "Building B4U docs with Astro..." -ForegroundColor Cyan
    npm run build
    if ($LASTEXITCODE -ne 0) {
        throw "Astro build failed with exit code $LASTEXITCODE."
    }

    Write-Host "Docs built successfully." -ForegroundColor Green
    Write-Host "Output: docs/dist/" -ForegroundColor Gray
}
finally {
    Pop-Location
}
