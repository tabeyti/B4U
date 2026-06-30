<img src="./B4U/Assets/icon.svg" width="64" />

# B4U Submit

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-12.0-8B44AC)](https://avaloniaui.net/)
[![License: Proprietary](https://img.shields.io/badge/License-Proprietary-red.svg)](LICENSE)

**B4U** is a modern, cross-platform Perforce desktop client built with Avalonia.
It is designed as a faster, more connected daily workflow than P4V, with dockable tools, richer review flows, and better large-result handling.

## Why Use B4U Over P4V?

- **Large-list pagination across core workflows**
  Users, Workspaces, Change Details, Pending file panes, and Swarm review file lists all use filter + pagination patterns for large result sets.
- **Connected navigation across tools**
  Nav, Pending, History, Diff, Change Details, Users, and Workspaces share context and explicit cross-tool flows so actions open exactly where you need to continue work.
- **Custom named layouts**
  Save multiple dock layouts, switch instantly, set defaults, and persist per-layout dock state.
- **Theming and visual customization**
  Theme mode support, app-owned icon/brush tokens, and runtime typography scaling.
- **Extended custom tools support**
  Define external tools with context placement, variable substitution, custom icons, and launcher/menu integration.
- **Integrated Swarm workflows (beyond "open in browser")**
  Native code review browsing, file/version navigation, threaded comments, line-comment overlay in diff, voting, and review actions.
- **Command observability**
  Dedicated Command Log for Perforce and Swarm calls, including timings, warnings, filtering, and copy/export-oriented inspection.
- **Modern offline/repair workflows**
  Reconcile preview/apply flow and submitted changelist/file undo flows with shared preview grids and progress plumbing.
- **Bounded parallel refresh behavior**
  Visible-tool refresh, in-place updates, and throttled grid/filter updates to keep large sessions responsive.

## Core Tools

- Nav
- Pending
- History
- Diff
- Blame
- Change Details
- Resolve
- Search
- Users
- Workspaces
- Bookmarks
- Command Log
- Code Review

See the full tool docs at [docs/src/content/docs/tools/README.md](docs/src/content/docs/tools/README.md).

## Documentation

- [Documentation Home](https://tabeyti.github.io/B4U/docs/)
- [Tools Guide](docs/src/content/docs/tools/README.md)
- [Features Guide](docs/src/content/docs/features/README.md)
- [Quick Start](docs/src/content/docs/quick-start.md)

## Installation

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) matching `global.json`
- [Perforce Command-Line Client (p4)](https://www.perforce.com/downloads/helix-command-line-client-p4) installed and in PATH

### Build from Source

#### Linux / WSL

```bash
# Clone the repository
git clone https://github.com/YOUR_USERNAME/B4U.git
cd B4U

# Install native build prerequisites first
sudo apt-get update
sudo apt-get install -y curl unzip pkg-config g++ libssl-dev libcurl4-openssl-dev

# Install dotnet in WSL and ensure it is on PATH
curl -sSL https://dot.net/v1/dotnet-install.sh -O
chmod +x ./dotnet-install.sh
./dotnet-install.sh --channel 10.0
export PATH="$PATH:$HOME/.dotnet"

# Keep dotnet first-run state inside the repo
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export AVALONIA_TELEMETRY_OPTOUT=1

# Build the native bridge
./native/setup.sh --perforce-release-version r25.3
./native/build.sh

# Restore and build managed projects
dotnet restore B4U.slnx
dotnet build B4U.slnx -nologo -m:1 --disable-build-servers -p:UsedAvaloniaProducts=

# Run
dotnet run --project B4U/B4U.csproj
```

#### Windows

```powershell
git clone https://github.com/YOUR_USERNAME/B4U.git
cd B4U

.\native\setup.ps1 -PerforceReleaseVersion "r25.3"
.\native\build.ps1

dotnet restore B4U.slnx
dotnet build B4U.slnx -nologo -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
dotnet run --project B4U\B4U.csproj
```

### Publishing / Packaging

For app release builds:

```powershell
.\Publish-B4U.ps1 -Configuration Release -RuntimeIdentifier win-x64 -Zip
```

This produces a self-contained publish under `artifacts/releases/` and validates native Perforce runtime dependencies in `Native/`.

### Releases

Releases are manual only. There is no tag or push-triggered CD path.

Use GitHub Actions **Release** workflow from the Actions tab, enter a version such as `1.0.0`, and leave **Draft** enabled for a reviewable release before publishing.

From a local checkout with GitHub CLI authenticated:

```powershell
.\scripts\release.ps1 -Version 1.0.0
```

On Windows, the script installs GitHub CLI with `winget` or Chocolatey if `gh` is not already available. You may still need to run `gh auth login` once before queueing a release.

The release workflow builds and tests on Windows, publishes a self-contained single-file `win-x64` archive, adds a SHA-256 checksum, creates tag `v<version>`, and creates a GitHub Release.

### Access Keys

Release builds require a signed offline access key on first launch. The app embeds only the public verification key.

Generate a key locally:

```powershell
.\scripts\new-access-key.ps1 -Subject "user@example.com"
```

The signing private key is generated under `.scratch/access-keys/b4u-access-private.pem` during setup work and is not committed. Move it to secure storage before issuing real keys.

## Project Structure

```text
B4U/              Main Avalonia application
B4U.Core/         Shared utilities
B4U.Perforce/     Perforce integration library + native bridge integration
B4U.Seeding/      Repository seeding and verification tool
B4U.Tests/        Unit and integration tests
```

## License

This project is proprietary and confidential. See [LICENSE](LICENSE).
