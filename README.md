<img src="./src/B4U/Assets/icon.svg" width="64" />

# B4U Submit

[![.NET](https://img.shields.io/badge/.NET-11.0-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-12.2-8B44AC)](https://avaloniaui.net/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**B4U Submit** is an independent, open-source desktop client for Perforce. Browse depots, review changes, compare revisions, and submit work from a dockable Avalonia workspace.

B4U's own source is MIT-licensed. You supply your Perforce server, credentials, and workspace. See the [third-party notices](THIRD_PARTY_NOTICES.md) for the included native bridge and dependencies.

[Quick start](docs/src/content/docs/quick-start.md) | [Build from source](#build-from-source) | [Contribute](CONTRIBUTING.md)

> B4U is an independently developed personal project. Development happens as time and interest permit. There are no guarantees regarding support, feature requests, compatibility or release schedules.

## What B4U does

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
- **Built-in visual and support tooling**
  Shader Workbench previews, configurable startup animation, native notifications, and a companion diagnostics viewer for investigating command and telemetry behavior.

## Tool Catalog

The current dockable tool catalog includes:

- [Nav](docs/src/content/docs/tools/nav.md) — browse depot and workspace paths.
- [Bookmarks](docs/src/content/docs/tools/bookmarks.md) — save files, folders, and changelists.
- [Pending](docs/src/content/docs/tools/pending.md) — manage pending changelists, opened files, shelves, and local change groups.
- [Users](docs/src/content/docs/tools/users.md) — browse users and route user context to related tools.
- [Streams](docs/src/content/docs/tools/streams.md) — browse stream specifications and relationships.
- [Labels](docs/src/content/docs/tools/labels.md) — manage labels and labeled files.
- [Workspaces](docs/src/content/docs/tools/workspaces.md) — browse and switch client workspaces.
- [Search](docs/src/content/docs/tools/search.md) — find submitted changelists with structured filters.
- [History](docs/src/content/docs/tools/history.md) — inspect submitted file and folder history.
- [Resolve](docs/src/content/docs/tools/resolve.md) — resolve file conflicts and hand off to merge tools.
- [Command Log](docs/src/content/docs/tools/command-log.md) — inspect Perforce and Swarm traffic.
- [Revision Graph](docs/src/content/docs/tools/revision-graph.md) — visualize file revision relationships.
- [Time-lapse](docs/src/content/docs/tools/time-lapse.md) — inspect line history for a file.
- [Diff](docs/src/content/docs/tools/diff.md) — compare files, revisions, shelves, and review content.
- [Blame](docs/src/content/docs/tools/blame.md) — show line attribution.
- [Change Details](docs/src/content/docs/tools/change-details.md) — inspect submitted changelists.
- [Code Review](docs/src/content/docs/tools/code-review.md) — work with Swarm/P4 Code Review in-client.
- [Merge and Copy](docs/src/content/docs/tools/merge-copy.md) — run branch, integrate, and copy workflows.

See the full tool docs at [docs/src/content/docs/tools/README.md](docs/src/content/docs/tools/README.md).

## Documentation

- [Documentation Home](https://tabeyti.github.io/B4U/docs/)
- [Tools Guide](docs/src/content/docs/tools/README.md)
- [Features Guide](docs/src/content/docs/features/README.md)
- [Quick Start](docs/src/content/docs/quick-start.md)

## Reviewing The Source

Start with the [Engineering Reviewer Guide](engineering/reviewer-guide.md). It provides a short reading path through the architecture, dependency map, representative code slices, known tradeoffs, and safe validation commands.

## Installation

[Download for Windows x64](https://github.com/tabeyti/B4U/releases/latest/download/B4U-win-x64.zip) · [SHA-256](https://github.com/tabeyti/B4U/releases/latest/download/B4U-win-x64.zip.sha256) · [Release notes](https://github.com/tabeyti/B4U/releases/latest)

Extract the entire ZIP before running B4U.exe. Keep the Native and Platform directories alongside it. To try changes newer than the latest release, follow the build instructions below.

### Prerequisites for a source build

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) matching `global.json`
- [Perforce Command-Line Client (p4)](https://www.perforce.com/downloads/helix-command-line-client-p4) installed and in PATH
- Rebuilding the Windows native bridge requires Visual Studio with the Desktop development with C++ workload. The standard Windows build uses the included bridge.

### Build from Source

The packaged target is Windows x64. Linux builds require a locally compiled bridge. See the [native build guide](native/README.md) for SDK and dependency details.

#### Linux / WSL

```bash
# Clone the repository
git clone https://github.com/tabeyti/B4U.git
cd B4U

# Install native build prerequisites first
sudo apt-get update
sudo apt-get install -y curl unzip pkg-config g++ libssl-dev libcurl4-openssl-dev

# Install dotnet in WSL and ensure it is on PATH
curl -sSL https://dot.net/v1/dotnet-install.sh -O
chmod +x ./dotnet-install.sh
./dotnet-install.sh --channel 11.0
export PATH="$PATH:$HOME/.dotnet"

# Keep dotnet first-run state inside the repo
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export AVALONIA_TELEMETRY_OPTOUT=1

# Build the native bridge
bash ./native/setup.sh --perforce-release-version r25.2
bash ./native/build.sh

# Restore and build managed projects
dotnet restore B4U.slnx
dotnet build B4U.slnx -nologo -m:1 --disable-build-servers -p:UsedAvaloniaProducts=

# Run
dotnet run --project src/B4U/B4U.csproj
```

#### Windows

```powershell
git clone https://github.com/tabeyti/B4U.git
cd B4U

.\scripts\windows-runtime.ps1
.\scripts\b4u.ps1 -Task Restore -Project Solution

.\scripts\b4u.ps1 -Task Build -Project Solution
.\scripts\b4u.ps1 -Task Test -NoBuild
.\scripts\b4u.ps1 -Task Run
```

The runtime script checks the included bridge and license files, downloads the pinned OpenSSL archive if required, and verifies the x64 DLLs. The Windows wrapper uses isolated output under `.scratch` and excludes live functional tests by default. See [Testing](engineering/development/testing.md) for focused runs.

### Build a local package

To create a Windows archive locally without contacting GitHub, run this from the repository root.

```powershell
.\scripts\publish.ps1 -Configuration Release -RuntimeIdentifier win-x64 -SingleFile -Zip
```

This produces a self-contained publish under `artifacts/releases/` and validates native Perforce runtime dependencies in `Native/`.

### Create a GitHub release

Releases are manual only. There is no tag or push-triggered CD path.

Use GitHub Actions **Release** workflow from the Actions tab, enter a version such as `1.0.0`, and leave **Draft** enabled for a reviewable release before publishing.

From a local checkout with GitHub CLI authenticated:

```powershell
.\scripts\release.ps1 -Version 1.0.0
```

On Windows, the script installs GitHub CLI with `winget` or Chocolatey if `gh` is not already available. You may still need to run `gh auth login` once before queueing a release.

The release workflow builds and tests on Windows, publishes a self-contained single-file `win-x64` archive, adds a SHA-256 checksum, creates tag `v<version>`, and creates a GitHub Release.

Pass `-PackageOnly` to produce the archive and checksum as workflow artifacts. See [Releasing B4U](engineering/development/releasing.md) for local rehearsals, desktop verification, and distribution checks.

## Project Structure

Open `B4U.slnx` at the repository root. All .NET projects, including tests and tools, live in [src/](src/). Repository commands live in [scripts/](scripts/). The [packages/](packages/) directory is a local NuGet feed.

| Project | Role |
|---------|------|
| [B4U](src/B4U/B4U.csproj) | Main Avalonia desktop application. |
| [B4U.UI](src/B4U.UI/B4U.UI.csproj) | Shared UI controls, themes, and resources used by the app and companion tools. |
| [B4U.UI.Playground](src/B4U.UI.Playground/B4U.UI.Playground.csproj) | Preview and exercise shared UI controls. |
| [B4U.Core](src/B4U.Core/B4U.Core.csproj) | Shared domain-independent core types and utilities. |
| [B4U.Perforce](src/B4U.Perforce/B4U.Perforce.csproj) | Managed Perforce integration and native bridge interop. |
| [B4U.NativeNotifications.Abstractions](src/B4U.NativeNotifications.Abstractions/B4U.NativeNotifications.Abstractions.csproj) | Cross-platform contracts for native notifications. |
| [B4U.Platform.Windows](src/B4U.Platform.Windows/B4U.Platform.Windows.csproj) | Windows-specific native notification implementation. |
| [B4U.Diagnostics.Core](src/B4U.Diagnostics.Core/B4U.Diagnostics.Core.csproj) | Shared diagnostics and telemetry types. |
| [B4U.Diagnostics](src/B4U.Diagnostics/B4U.Diagnostics.csproj) | Companion diagnostics viewer for captured app telemetry and command behavior. |
| [B4U.Shaders](src/B4U.Shaders/B4U.Shaders.csproj) | Shared shader contracts and GLSL-to-SkSL adaptation. |
| [B4U.ShaderGenerator](src/B4U.ShaderGenerator/B4U.ShaderGenerator.csproj) | Incremental source generator for production shader definitions. |
| [B4U.ShaderWorkbench](src/B4U.ShaderWorkbench/B4U.ShaderWorkbench.csproj) | Shader editing and preview workbench for the app’s visual effects. |
| [B4U.SplashPreview](src/B4U.SplashPreview/B4U.SplashPreview.csproj) | Preview application for startup splash animation work. |
| [B4U.ExternalToolsProbe](src/B4U.ExternalToolsProbe/B4U.ExternalToolsProbe.csproj) | Diagnostic executable for validating external-tool argument substitution. |
| [B4U.Seeding](src/B4U.Seeding/B4U.Seeding.csproj) | Perforce repository seeding and verification utility. |
| [B4U.Tests](src/B4U.Tests/B4U.Tests.csproj) | Unit, UI, and integration test suite. |

Native bridge sources and build scripts live in [native/](native/), while user-facing documentation is maintained in [docs/](docs/).

## Development and Contribution

- [Engineering Documentation](engineering/README.md)
- [Reviewer Guide](engineering/reviewer-guide.md)
- [Architecture Overview](engineering/architecture.md)
- [Testing For Reviewers](engineering/testing-for-reviewers.md)
- [Contributing Guide](CONTRIBUTING.md)
- [Code of Conduct](CODE_OF_CONDUCT.md)
- [Third-Party Notices](THIRD_PARTY_NOTICES.md)
- [Native Perforce Bridge](native/README.md)

## License

B4U source code is available under the [MIT License](LICENSE). Third-party components retain their own licenses. See [Third-Party Notices](THIRD_PARTY_NOTICES.md).
