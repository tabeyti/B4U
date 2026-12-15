# Compatibility packages

The local feed holds 11 Dock packages for saved layouts and nested drop handling, plus two ReactiveUI generator packages for RxVoid support. Their NuGet metadata declares MIT. See [Dock](../../third-party-licenses/Dock.txt) and [ReactiveUI](../../third-party-licenses/ReactiveUI.SourceGenerators.txt). The hashes in [packages.sha256](patches/packages.sha256) identify the archives used by the solution. Run `.\scripts\verify-packages.ps1` before restore to check the tracked feed.

The Dock packages contain absolute debug-symbol paths under the original build directory. These paths contain no Windows user profile. The corresponding portable symbols matched the SHA-256 checksums of all three patched C# source files with CRLF line endings. Both patches were checked against clean upstream Git indexes. The manifests identify upstream revisions and omit local changes, so retain the patches with the feed.

## Rebuild in clean working directories

From B4U's repository root, start with the generator. The patch adds the build script and changes the generated no-value command type.

```powershell
$repo = (Get-Location).Path
$output = Join-Path $repo '.scratch/repacked'
git clone https://github.com/reactiveui/ReactiveUI.SourceGenerators.git .scratch/generators
git -C .scratch/generators checkout --detach 3c0aa37f4c097350ce758ff778acaa079818b22b
git -C .scratch/generators apply "$repo/engineering/development/patches/reactiveui-rxvoid.patch"
Push-Location .scratch/generators
try { .\build-b4u.ps1 -OutputPath $output } finally { Pop-Location }
```

For Dock, use upstream v12.2.0. The patch includes the nested drop regression test, ReactiveUI integration and Newtonsoft serialization changes.

```powershell
git clone https://github.com/wieslawsoltes/Dock.git .scratch/dock
git -C .scratch/dock checkout --detach 903b4b2d37a249f90846c694d72303c1217f130d
git -C .scratch/dock apply "$repo/engineering/development/patches/dock-12.2.patch"
$projects = Get-ChildItem "$repo/packages/Dock*.12.2.0-b4u.1.nupkg"
Push-Location .scratch/dock
try {
    foreach ($package in $projects) {
        $id = $package.Name.Replace('.12.2.0-b4u.1.nupkg', '')
        dotnet pack "src/$id/$id.csproj" -c Release --version-suffix b4u.1 -o $output `
            -p:ReactiveUIVersion=24.0.0 -p:ReactiveUISourceGeneratorsVersion=3.1.0-b4u.1 `
            --source $output --source https://api.nuget.org/v3/index.json
        if ($LASTEXITCODE) { throw "Pack failed for $id" }
    }
} finally { Pop-Location }
```

Review the generated package metadata, dependencies and content before updating any pin. Toolchain, path and archive metadata can change bytes. Use a new package version for changed inputs to avoid stale NuGet caches.
