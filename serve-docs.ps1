# Serve the B4U Astro documentation site locally.
# Usage: .\serve-docs.ps1

$ErrorActionPreference = "Stop"

Push-Location (Join-Path $PSScriptRoot "docs")
try {
    if (-not (Test-Path "node_modules")) {
        Write-Host "Installing docs dependencies..." -ForegroundColor Cyan
        npm ci
        if ($LASTEXITCODE -ne 0) {
            throw "npm ci failed with exit code $LASTEXITCODE."
        }
    }

    Write-Host "Starting Astro dev server..." -ForegroundColor Cyan
    npm run dev
}
finally {
    Pop-Location
}
