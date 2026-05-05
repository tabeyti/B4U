# B4U Documentation

Welcome to the B4U documentation. This landing page provides a structured overview of the application, its architecture, and how to approach the guides and reference material.

## B4U at a Glance

B4U is a modern, cross-platform desktop client for Perforce. It provides a tool-based interface with dockable panels, reactive state management, and a modular architecture designed for extensibility.

## Core Concepts

B4U is built around these key concepts:

- **Tools**: Dockable panels that provide specific functionality (Pending, History, Diff, etc.)
- **AppState**: Shared navigation/session context that tools subscribe to for cross-tool coordination
- **Services**: Business logic and Perforce integration via dependency injection
- **Layouts**: User-defined arrangements of tools that can be saved and restored

## Architecture Overview

B4U follows strict MVVM and SOLID principles:

- **Views** (Avalonia XAML): Passive visual composition only
- **ViewModels**: State, commands, reactive composition via ReactiveUI
- **Services**: Business logic, Perforce operations, cross-tool coordination
- **Infrastructure**: File system, persistence, external integrations

This separation keeps the codebase testable, maintainable, and extensible.

## Documentation Sections

### Getting Started

- [Quick Start](quick-start.md) - Build and run B4U
- [Architecture](architecture.md) - Understand the codebase structure

### Tools

Individual documentation for each dockable tool:

- [Tools Overview](tools/README.md)
- [Nav Tool](tools/nav.md) - Depot and workspace tree browser
- [Pending Tool](tools/pending.md) - Pending changelists with grouping
- [History Tool](tools/history.md) - File revision history
- [Diff Tool](tools/diff.md) - Side-by-side diff viewer
- [And more...](tools/README.md)

### Features

Cross-cutting features and systems:

- [Features Overview](features/README.md)
- [Authentication](features/authentication.md) - Automatic password handling
- [Change Groups](features/change-groups.md) - User-defined changelist groupings
- [Drag and Drop](features/drag-drop.md) - Drag-drop operations
- [And more...](features/README.md)

### Development

- [Engineering Guide (AGENTS.md)](development/agents.md) - Architectural rules and coding standards
- [Adding a Tool](development/adding-a-tool.md) - Step-by-step guide
- [Adding a Service](development/adding-a-service.md) - Service creation pattern
- [Perforce API](development/perforce-api.md) - Adding P4 commands

### Technical Design

- [Technical Design](design/technical-design.md) - Overall technical design
- [Resolve Tool Design](design/resolve-tool-design.md) - Conflict resolution feature
- [Sync Feature Design](design/sync-feature-design.md) - Get Latest operations
- [External Tools Design](design/external-tools-design.md) - CLI tool integration

## How to Approach the Documentation

1. **New to B4U?** Start with [Quick Start](quick-start.md) and [Architecture](architecture.md)
2. **Building a feature?** Read [AGENTS.md](development/agents.md) first, then the relevant tool/feature docs
3. **Adding a tool?** Follow [Adding a Tool](development/adding-a-tool.md)
4. **API reference?** Use the [API Documentation](../api/index.md)

## Getting Help

For questions, issues, or contributions, use the GitHub repository.
