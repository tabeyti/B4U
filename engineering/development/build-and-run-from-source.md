# Build And Run From Source

This is the maintainer/developer guide for building and running B4U from source.

For user onboarding, use [Quick Start](../../docs/src/content/docs/quick-start.md).

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) matching `global.json`
- [Perforce Command-Line Client (p4)](https://www.perforce.com/downloads/helix-command-line-client-p4) installed and in `PATH`
- A Perforce server and valid credentials for connected workflows only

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

In [MainWindow.axaml](../../src/B4U/Views/MainWindow.axaml), set `PreviewIsCompactMode` to `True` for compact spacing or `False` for regular spacing. The designer loads the flag and styles together from the open AXAML source, so switching modes only requires the pre-existing desktop build that starts the designer.

The designer applies the saved appearance settings and skips Perforce sessions, authentication, and other runtime startup services. Open [PasswordDialogView.axaml](../../src/B4U/Views/Dialogs/PasswordDialogView.axaml) directly to preview the login form.

## Native Bridge Rebuild

On Windows the [isolated build](native-distribution.md) leaves the candidate under `.scratch/native-build` for comparison.

```powershell
.\native\rebuild-windows.ps1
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

## Local package feed

The repository contains 11 Dock packages and two ReactiveUI source generator packages. The [compatibility package guide](compatibility-packages.md) includes upstream revisions, patches, rebuild commands and hashes. TreeDataGrid 12.0.0 and HotAvalonia 3.1.3 resolve from NuGet.org.

## Configuration Files

| File | Purpose |
| --- | --- |
| `appsettings.json` | Application settings |
| `usersettings.json` | User preferences |
| `layoutsettings.json` | Layout definitions |
| `docklayout.json` | Current dock arrangement |
