# Quick Start

This guide walks you through building and running B4U from source.

## Prerequisites

Before you begin, ensure you have:

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) matching `global.json`
- [Perforce Command-Line Client (p4)](https://www.perforce.com/downloads/helix-command-line-client-p4) installed and in PATH
- A Perforce server to connect to (with valid credentials)

### Linux-specific prerequisites

For Ubuntu/WSL, install the managed and native build prerequisites first:

```bash
sudo apt-get update
sudo apt-get install -y curl unzip pkg-config g++ libssl-dev libcurl4-openssl-dev
```

Install .NET using the script path that works cleanly in WSL, then ensure `$HOME/.dotnet` is on `PATH`:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -O
chmod +x ./dotnet-install.sh
./dotnet-install.sh --channel 9.0
export PATH="$PATH:$HOME/.dotnet"
```

If you want the `dotnet` command available in future shells, add the same export to `~/.bashrc`.

After that, bootstrap the native bridge:

```bash
./native/setup.sh --perforce-release-version r25.3
./native/build.sh
```

## Clone and Build

```bash
# Clone the repository
git clone https://github.com/YOUR_USERNAME/B4U.git
cd B4U

# Linux/WSL: keep dotnet first-run state inside the repo
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export AVALONIA_TELEMETRY_OPTOUT=1

# Restore dependencies
dotnet restore B4U.slnx

# Build the solution
dotnet build B4U.slnx -nologo -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

## Run the Application

```bash
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export AVALONIA_TELEMETRY_OPTOUT=1
dotnet run --project B4U/B4U.csproj
```

On first launch, B4U will:

1. Create configuration files in your user data folder.
2. Attempt to connect to Perforce using your environment settings (`P4PORT`, `P4USER`, `P4CLIENT`).

## Native Bridge

If you need to rebuild the native Perforce bridge from source, use:

```powershell
.\native\setup.ps1
.\native\build.ps1
```

```bash
./native/setup.sh
./native/build.sh
```

The old batch scripts were removed. On Windows, use `native/setup.ps1` and `native/build.ps1`. On Linux, use `native/setup.sh` and `native/build.sh`.

## Verifying Perforce Connectivity

Before launching B4U on Linux, verify that the WSL instance can reach your server:

```bash
p4 -p "$P4PORT" -u "$P4USER" -c "$P4CLIENT" info
```

If you use SSL and this is the first connection from WSL, you may need to trust the server fingerprint first:

```bash
p4 trust
```

## Local Package Feed

The repository carries a local `nuget.config` and checked-in `packages/TreeDataGrid.12.0.0.*` artifacts so restore can resolve the Avalonia 12-compatible `TreeDataGrid` package.

## Configuration

B4U stores configuration in your user data folder:

| File | Purpose |
| --- | --- |
| `appsettings.json` | Application settings |
| `usersettings.json` | User preferences |
| `layoutsettings.json` | Layout definitions |
| `docklayout.json` | Current dock arrangement |

## Next Steps

- [Architecture Overview](architecture.md) - Understand the codebase
- [Tools Guide](tools/README.md) - Learn about available tools
- [Engineering Guide](development/agents.md) - Read before contributing
- [Avalonia 12 Migration](development/avalonia-12-migration.md) - Review package, dispatcher, test, and native-build changes
