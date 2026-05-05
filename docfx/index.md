# B4U Documentation

B4U is a modern, cross-platform desktop client for [Perforce](https://www.perforce.com/); an alternative to P4V built with Avalonia and a modular MVVM architecture.

## Highlights

- **Cross-platform**: Windows, macOS, and Linux support via Avalonia
- **Modern UI**: Clean interface with Semi.Avalonia theme and dockable tool panels
- **Tool-based architecture**: Modular tools that can be arranged into custom layouts
- **Reactive**: Built on ReactiveUI for responsive, real-time updates
- **Extensible**: Designed for future plugin/extension support

## Architecture

B4U follows a strict layered architecture:

- **UI Layer** (Avalonia Views + XAML): Visual composition only
- **Presentation Layer** (ViewModels): State, commands, reactive composition
- **Domain/Services**: Business logic, parsing, validation
- **Infrastructure**: File system, persistence, Perforce integration

The application uses a tool-based design where each major feature is a dockable panel that can be arranged into custom layouts.

## Project Structure

| Project | Description |
| --- | --- |
| `B4U/` | Main Avalonia application (Views, ViewModels, Services, State) |
| `B4U.Core/` | Shared core types and utilities |
| `B4U.Perforce/` | Perforce integration library (records, service, extensions) |
| `B4U.Tests/` | Unit and integration tests |

## Get Started

Recommended path:

1. [Quick Start](articles/quick-start.md) to build and run B4U
2. [Architecture Overview](articles/architecture.md) to understand the codebase
3. [Tools Guide](articles/tools/README.md) to learn about available tools
4. [Features Guide](articles/features/README.md) for cross-cutting features

## Key Technologies

| Technology | Purpose |
| --- | --- |
| [Avalonia](https://avaloniaui.net/) | Cross-platform .NET UI framework |
| [ReactiveUI](https://reactiveui.net/) | Reactive MVVM framework |
| [Dock.Avalonia](https://github.com/wieslawsoltes/Dock) | Docking layout system |
| [Semi.Avalonia](https://github.com/irihitech/Semi.Avalonia) | Modern theme |
| [Ursa](https://github.com/irihitech/Ursa.Avalonia) | UI component library |
| [Splat](https://github.com/reactiveui/splat) | Dependency injection |
| [Serilog](https://serilog.net/) | Structured logging |

## Documentation Sections

- [Articles](articles/README.md) - Guides, tutorials, and conceptual documentation
- [API Documentation](api/index.md) - Generated API reference from source code

## GitHub

B4U is developed in the open. Visit the repository for source code, issues, and contributions:
[B4U on GitHub](https://github.com/YOUR_USERNAME/B4U)

## License

B4U is proprietary and confidential. See the repository [LICENSE](https://github.com/YOUR_USERNAME/B4U/blob/main/LICENSE) for details.

