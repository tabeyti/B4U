# Build and serve B4U documentation locally
# Usage: .\serve-docs.ps1

$ErrorActionPreference = "Stop"

Write-Host "Building and serving B4U documentation..." -ForegroundColor Cyan

# Restore dotnet tools (includes docfx)
dotnet tool restore

# Build the solution first (required for API docs generation)
Write-Host "Building solution..." -ForegroundColor Yellow
dotnet build -c Release

# Run DocFX with serve
Write-Host "Running DocFX with local server..." -ForegroundColor Yellow
dotnet docfx docfx/docfx.json --serve

# Server will be available at http://localhost:8080
