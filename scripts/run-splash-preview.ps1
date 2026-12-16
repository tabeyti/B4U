param(
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$env:DOTNET_CLI_HOME = Join-Path $repoRoot '.dotnet-home'
$env:AVALONIA_TELEMETRY_OPTOUT = '1'

$arguments = @(
    'run',
    '--project',
    (Join-Path $repoRoot 'src/B4U.SplashPreview/B4U.SplashPreview.csproj'),
    '--artifacts-path',
    (Join-Path $repoRoot '.scratch'),
    '-p:UsedAvaloniaProducts='
)

if ($NoBuild)
{
    $arguments += '--no-build'
}

dotnet @arguments
