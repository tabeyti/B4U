# Build And Run From Source

This is the maintainer/developer guide for building and running B4U from source.

For user onboarding, use [Quick Start](../../docs/src/content/docs/quick-start.md).

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) matching `global.json`
- [Perforce Command-Line Client (p4)](https://www.perforce.com/downloads/helix-command-line-client-p4) installed and in `PATH`
- A Perforce server and valid credentials

### Linux/WSL Prerequisites

```bash
sudo apt-get update
sudo apt-get install -y curl unzip pkg-config g++ libssl-dev libcurl4-openssl-dev
```

Install .NET in WSL and expose it on `PATH`:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -O
chmod +x ./dotnet-install.sh
./dotnet-install.sh --channel 11.0
export PATH="$PATH:$HOME/.dotnet"
```

Persist it for future shells if needed (`~/.bashrc`).

From the repository root, bootstrap the Linux native bridge:

```bash
bash ./native/setup.sh --perforce-release-version r25.2
bash ./native/build.sh
```

## Windows x64 build

```powershell
git clone https://github.com/tabeyti/B4U.git
cd B4U
.\scripts\windows-runtime.ps1
.\scripts\b4u.ps1 -Task Restore -Project Solution
.\scripts\b4u.ps1 -Task Build -Project Solution
.\scripts\b4u.ps1 -Task Test -NoBuild
```

The script builds into isolated `.scratch` artifacts so Visual Studio design-time builds and running app instances do not lock normal `bin`/`obj` output.

Raw fallback:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet restore B4U.slnx -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build B4U.slnx -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
```

## Run The App

```powershell
.\scripts\b4u.ps1 -Task Run
```

Smoke-run without leaving the app open:

```powershell
.\scripts\b4u.ps1 -Task Run -RunSmokeSeconds 5
```

## Preview Compact Mode

In [MainWindow.axaml](../../B4U/Views/MainWindow.axaml), set `PreviewIsCompactMode` to `True` for compact spacing or `False` for regular spacing. The designer loads the flag and styles together from the open AXAML source, so switching modes only requires the pre-existing desktop build that starts the designer.

The designer applies the saved appearance settings and skips Perforce sessions, authentication, and other runtime startup services. Open [PasswordDialogView.axaml](../../B4U/Views/Dialogs/PasswordDialogView.axaml) directly to preview the login form.

## Native Bridge Rebuild

Windows:

```powershell
.\native\setup.ps1
.\native\build.ps1
```

Linux:

```bash
bash ./native/setup.sh
bash ./native/build.sh
```

## Verify Perforce Connectivity

```bash
p4 -p "$P4PORT" -u "$P4USER" -c "$P4CLIENT" info
```

If SSL trust is not established yet:

```bash
p4 trust
```

## Local Package Feed Note

The repo includes a local `nuget.config` and checked-in compatibility packages:

- `TreeDataGrid.12.0.0.*` provides the Avalonia 12-compatible TreeDataGrid build.
- `Dock.*.12.2.0-b4u.1` is built from upstream tag `v12.2.0` on the
  `b4u/dock-12.2` branch at `C:\dev\projects\other\Dock`. This build retains
  B4U's `ForwardDropToAncestorDock` behavior and the Newtonsoft JSON format
  used by existing saved layouts. To repack from the B4U root, use `dotnet pack`
  on the Dock projects matching the package IDs in `packages/`, with
  `-c Release --version-suffix b4u.1`, `-p:ReactiveUIVersion=24.0.0`, and
  `-p:ReactiveUISourceGeneratorsVersion=3.1.0-b4u.1`. Use `packages/` and
  NuGet.org as restore sources so the patched generator is available.
- `ReactiveUI.SourceGenerators.3.1.0-b4u.1` is based on upstream commit
  `3c0aa37f4c097350ce758ff778acaa079818b22b`. It changes the generated no-value
  command type from `System.Reactive.Unit` to ReactiveUI 24's
  `ReactiveUI.Primitives.RxVoid`. The matching
  `ReactiveUI.SourceGenerators.Analyzers.CodeFixes` package is included because it
  is a package dependency. The patched source is maintained at
  `C:\dev\projects\other\ReactiveUI.SourceGenerators` on the
  `b4u/rxvoid-compat` branch; run `build-b4u.ps1` there to reproduce both
  compatibility packages.

The application, companion tools, and headless tests use Avalonia `12.2.1`.
The Dock and TreeDataGrid compatibility packages above resolve against this
version, and hot reload uses the public HotAvalonia `3.1.3` package.

## Configuration Files

| File | Purpose |
| --- | --- |
| `appsettings.json` | Application settings |
| `usersettings.json` | User preferences |
| `layoutsettings.json` | Layout definitions |
| `docklayout.json` | Current dock arrangement |
