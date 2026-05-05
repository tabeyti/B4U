# Build B4U documentation with DocFX
# Usage: .\build-docs.ps1

$ErrorActionPreference = "Stop"

Write-Host "Building B4U documentation..." -ForegroundColor Cyan

# Restore dotnet tools (includes docfx)
dotnet tool restore

# Build the solution first (required for API docs generation)
Write-Host "Building solution..." -ForegroundColor Yellow
dotnet build -c Release

# Run DocFX
Write-Host "Running DocFX..." -ForegroundColor Yellow
dotnet docfx docfx/docfx.json

Write-Host "Documentation built successfully!" -ForegroundColor Green
Write-Host "Output: _site/" -ForegroundColor Gray
