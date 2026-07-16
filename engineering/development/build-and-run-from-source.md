# Build And Run From Source

This is the maintainer/developer guide for building and running B4U from source.

For user onboarding, use [Quick Start](../../docs/src/content/docs/quick-start.md).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) matching `global.json`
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
./dotnet-install.sh --channel 10.0
export PATH="$PATH:$HOME/.dotnet"
```

Persist it for future shells if needed (`~/.bashrc`).

Bootstrap the native bridge:

```bash
./native/setup.sh --perforce-release-version r25.3
./native/build.sh
```

## Clone And Build

```powershell
git clone https://github.com/YOUR_USERNAME/B4U.git
cd B4U
.\scripts\b4u.ps1 -Task Build -Project Solution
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

## Native Bridge Rebuild

Windows:

```powershell
.\native\setup.ps1
.\native\build.ps1
```

Linux:

```bash
./native/setup.sh
./native/build.sh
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

The repo includes a local `nuget.config` and checked-in `packages/TreeDataGrid.12.0.0.*` artifacts so restore can resolve the Avalonia 12-compatible `TreeDataGrid` package.

## Configuration Files

| File | Purpose |
| --- | --- |
| `appsettings.json` | Application settings |
| `usersettings.json` | User preferences |
| `layoutsettings.json` | Layout definitions |
| `docklayout.json` | Current dock arrangement |
