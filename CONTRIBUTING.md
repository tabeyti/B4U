# Contributing to B4U

Thank you for your interest in contributing to B4U! This document provides guidelines and information for contributors.

## Getting Started

### Prerequisites

- **.NET 10 SDK** matching `global.json`
- **Visual Studio 2022**, **Rider**, or **VS Code** with C# extensions
- **Perforce Command-Line Client (p4)** installed and in PATH
- Access to a Perforce server for testing

### Building the Project

```bash
# Clone the repository
git clone https://github.com/YOUR_USERNAME/B4U.git
cd B4U

# Build into isolated artifacts
.\scripts\b4u.ps1 -Task Build -Project Solution

# Run
.\scripts\b4u.ps1 -Task Run
```

## Development Guidelines

Please read `AGENTS.md` thoroughly before contributing. It contains the authoritative architectural and coding rules for this project.

### Key Principles

1. **SOLID principles are non-negotiable** - Every class has one responsibility, depend on abstractions, etc.
2. **MVVM is strict** - Views are passive, ViewModels are testable, no UI logic in code-behind
3. **ReactiveUI with Source Generators** - Use `[Reactive]` and `[ReactiveCommand]` attributes
4. **No reflection** - Prefer source generators; ask before introducing reflection
5. **Performance matters** - Use `Span<T>`, avoid LINQ in hot paths, minimize allocations

### Code Style

- Use compiled bindings with explicit `x:DataType`
- Follow existing naming conventions (`FooViewModel` maps to `FooView`)
- All public APIs must be documented
- No code-behind event handlers (except `InitializeComponent()`)

### Architecture

```
B4U/              # Main Avalonia application
|-- ViewModels/   # MVVM ViewModels
|-- Views/        # XAML Views
|-- Services/     # Business logic and integrations
|-- State/        # AppState for shared navigation/session context
`-- Configuration/

B4U.Core/         # Shared utilities
B4U.Perforce/     # Perforce integration library
B4U.Seeding/      # Repository seeding and verification tool
B4U.Tests/        # Unit and integration tests
```

## How to Contribute

### Reporting Issues

- Search existing issues first to avoid duplicates
- Use the issue templates when available
- Include reproduction steps, expected vs actual behavior
- Mention your OS, .NET version, and B4U version

### Submitting Changes

1. **Fork** the repository
2. **Create a branch** from `main` for your feature/fix
   ```bash
   git checkout -b feature/your-feature-name
   ```
3. **Make your changes** following the guidelines in `AGENTS.md`
4. **Write/update tests** - All production code should have test coverage
5. **Run tests locally**
   ```bash
   .\scripts\b4u.ps1 -Task Test
   ```
6. **Commit** with clear, descriptive messages
7. **Push** to your fork and open a **Pull Request**

### Pull Request Guidelines

- Reference any related issues
- Describe what changes you made and why
- Ensure CI passes (build + tests)
- Keep PRs focused - one feature/fix per PR
- Be responsive to review feedback

### Adding New Features

For significant features:

1. Open an issue first to discuss the approach
2. Follow the "Add a New Tool" or "Add a New Service" checklists in `AGENTS.md`
3. Add appropriate tests
4. Update documentation if needed

## Testing

- **Unit tests**: xUnit for ViewModels and services
- **UI tests**: Avalonia Headless for view testing
- **Integration tests**: For Perforce operations and persistence

```bash
# Run all tests
.\scripts\b4u.ps1 -Task Test

# Run specific test project
.\scripts\b4u.ps1 -Task Build -Project Tests
```

## Questions?

- Open a GitHub Discussion for general questions
- Open an Issue for bugs or feature requests

## License

By contributing, you agree that your contributions may be used under the terms of the repository license and any contributor agreement or assignment requested by the project owner.

