![](./B4U/Assets/icon.svg)
# B4U

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-12.0-8B44AC)](https://avaloniaui.net/)
[![License: Proprietary](https://img.shields.io/badge/License-Proprietary-red.svg)](LICENSE)

**B4U** is a modern, cross-platform desktop client for [Perforce](https://www.perforce.com/), an alternative to P4V, built with Avalonia and a modular MVVM architecture.

## Features

- **Cross-platform**: Windows, macOS, and Linux support via Avalonia
- **Modern UI**: Clean interface with Semi.Avalonia theme and dockable tool panels
- **Tool-based architecture**: Modular tools that can be arranged into custom layouts
- **Reactive**: Built on ReactiveUI for responsive, real-time updates
- **Extensible**: Designed for future plugin/extension support

## Docs

- [Documentation Home](docfx/index.md)
- [Tools Guide](docfx/articles/tools/README.md)
- [Quick Start](docfx/articles/quick-start.md)

### Current Tools

| Tool | Status | Description |
|------|--------|-------------|
| Depot Tree | Partial | Navigate depot hierarchy |
| Pending Changes | Partial | View and manage pending changelists |
| History | Partial | File revision history |
| Diff View | Mostly Complete | Side-by-side diff viewer |
| Search | Minimal | Search files and changes |
| Users | Complete | Browse workspace users |
| Bookmarks | Complete | Quick access to files, folders, and changelists |
| External Tools | Complete | User-defined CLI tool integration |

### External Tools

B4U supports user-defined external toolsÃ¢â‚¬â€CLI programs or scripts that integrate with the client, similar to P4V's Custom Tools feature. External tools can:

- Appear in context menus for files, changelists, and depot tree items
- Use variable substitution (`%f` for depot files, `%c` for changelist, etc.)
- Display custom icons (image files or Material Design icons)
- Hot-reload when the configuration file changes

Configure external tools via the management dialog (access from Tools menu or settings).

### Keyboard Shortcuts

- `Ctrl+Tab`: Open the tool switcher and preselect the last focused tool.
- `Ctrl+Shift+Tab`: Open the tool switcher and move backward through the visible switcher list.
- `Alt+Left`: Move backward through focused tool history.
- `Alt+Right`: Move forward through focused tool history, wrapping when you reach the end.
- `Alt+D`: Focus the path bar.
- `Ctrl+W`: Close the active diff document tab.

## Screenshots

<!-- TODO: Add screenshots -->
*Screenshots coming soon*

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

### Packaging

`Zip-B4U.ps1` creates a filtered source archive from the repository root. It excludes build output, VCS/editor directories, selected vendored directories such as `docfx/api` and `native/openssl-1.1.1`, and generated DocFX API YAML under `docfx/api/`.

To produce a renamed variant before zipping, pass literal replacement strings:

```powershell
.\Zip-B4U.ps1 -RenameFrom 'X' -RenameTo 'Y'
```

That replacement applies to both file contents and relative file names inside the archive.

For an app release build, use `Publish-B4U.ps1`:

```powershell
.\Publish-B4U.ps1 -Configuration Release -RuntimeIdentifier win-x64 -Zip
```

This produces a self-contained publish under `artifacts/releases/` and can optionally zip it. Add `-SingleFile` to attempt a single-file variant. The script defaults to `--no-restore`; pass `-Restore` when you explicitly want a restore.

If your shell has a broken proxy set (for example `127.0.0.1:9`), the script clears proxy environment variables before invoking `dotnet`. Use `-KeepProxy` to opt out.

### Avalonia 12 Notes

- The repo now targets Avalonia 12 and keeps the MIT-licensed `TreeDataGrid` package in `packages/` with a local `nuget.config` feed.
- UI-thread-affine `TreeDataGrid` tests run with `Avalonia.Headless.XUnit` and `[AvaloniaFact]`.
- Native bridge setup/build uses `native/setup.ps1` and `native/build.ps1` on Windows, and `native/setup.sh` and `native/build.sh` on Linux.

For migration details, see [docfx/articles/development/avalonia-12-migration.md](docfx/articles/development/avalonia-12-migration.md).

## Project Structure

```
B4U/              # Main Avalonia application
|-- ViewModels/   # MVVM ViewModels
|-- Views/        # XAML Views
|-- Services/     # Business logic
|-- State/        # Reactive application state
`-- Configuration/

B4U.Core/         # Shared utilities
B4U.Perforce/     # Perforce integration library
B4U.Seeding/      # Repository seeding and verification tool
B4U.Tests/        # Unit and integration tests
```

## Architecture

```mermaid
graph TD
  subgraph App
    B4U["B4U (Avalonia App)"]
  end
  subgraph Libraries
    B4UCore["B4U.Core"]
    B4UPerf["B4U.Perforce"]
  end

  B4U --> B4UCore
  B4U --> B4UPerf

  subgraph Key Dependencies
    Avalonia["Avalonia 12.0"]:::ext
    Dock["Dock.Avalonia"]:::ext
    ReactiveUI["ReactiveUI"]:::ext
    Serilog["Serilog"]:::ext
  end

  B4U --> Avalonia
  B4U --> Dock
  B4U --> ReactiveUI
  B4U --> Serilog

  classDef ext fill:#eef6ff,stroke:#5b8def,stroke-width:1px,color:#111;
```

### Key Technologies

- **[Avalonia](https://avaloniaui.net/)** - Cross-platform .NET UI framework
- **[ReactiveUI](https://reactiveui.net/)** - Reactive MVVM framework
- **[Dock.Avalonia](https://github.com/wieslawsoltes/Dock)** - Docking layout system
- **[Semi.Avalonia](https://github.com/irihitech/Semi.Avalonia)** - Modern theme
- **[Ursa](https://github.com/irihitech/Ursa.Avalonia)** - UI component library

## Documentation

B4U uses [DocFX](https://dotnet.github.io/docfx/) for documentation, providing both conceptual articles and API reference.

### Building Documentation

```bash
# Build documentation
.\build-docs.ps1

# Build and serve locally (http://localhost:8080)
.\serve-docs.ps1
```

### Documentation Structure

- **[docfx/](docfx/)** - DocFX configuration and articles (source of truth)
  - `articles/tools/` - Tool documentation
  - `articles/features/` - Feature documentation
  - `articles/design/` - Technical design documents
  - `articles/development/` - Development guides
- **[AGENTS.md](AGENTS.md)** - Engineering guide and architectural rules

## License

This project is proprietary and confidential. See the [LICENSE](LICENSE) file for details.

## Acknowledgments

- :poland: [Wiesław Šoltés](https://github.com/wieslawsoltes) for Dock, ProDiagnostics, updated/current TreeDataGrid, and more. Maaaad respect.
- :cn: [irihitech](https://github.com/irihitech/) for Semi theme and Ursa UI lib. Beautiful.
- :estonia: [Avalonia](https://avaloniaui.net/) team for the cross-platform UI framework.
- [ReactiveUI](https://www.reactiveui.net/) team for the reactive MVVM framework.
