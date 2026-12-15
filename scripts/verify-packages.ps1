# Verify exactly the local packages a new clone will restore.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$expected = @{}
foreach ($line in Get-Content -LiteralPath "$root/engineering/development/patches/packages.sha256") {
    if ($line -cnotmatch '^([0-9a-f]{64})  (packages/[A-Za-z0-9.-]+\.nupkg)$') {
        throw "Invalid package manifest line: $line"
    }
    $expected.Add($Matches[2], $Matches[1])
}
$files = @(git -C $root ls-files -- packages)
if ($LASTEXITCODE -ne 0 -or !$files.Count) { throw 'Cannot enumerate the tracked NuGet feed.' }
foreach ($file in $files) {
    if (!$expected.ContainsKey($file)) { throw "Unreviewed package: $file" }
    $hash = (Get-FileHash -LiteralPath (Join-Path $root $file) -Algorithm SHA256).Hash
    if ($hash -ne $expected[$file]) { throw "Changed package: $file" }
    $expected.Remove($file)
}
if ($expected.Count) { throw "Missing tracked packages: $($expected.Keys -join ', ')" }
Write-Host "Verified $($files.Count) tracked compatibility packages."
