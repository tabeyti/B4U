# B4U

[![Status](https://img.shields.io/badge/status-initial%20setup-orange)](#current-state)

`B4U` is the source repository for `B4U Submit`, a desktop client for Perforce.

## Current State

This repository is in its early foundation phase.

Current contents:

- repository metadata and ignore rules
- contribution and engineering guidance
- GitHub issue, PR, and CI scaffolding
- licensing and redistribution notes
- `B4U.Core`, the shared core library
- `B4U.Perforce`, the Perforce integration library
- `B4U.Tests`, focused tests for the current core and Perforce surface
- `native/`, local fetch and build scripts for the native wrapper

Current development priorities:

- desktop application shell
- primary workflows such as pending changes, history, diff, and navigation

## Product Naming

- Source and repository name: `B4U`
- Application name: `B4U Submit`

## Documentation

- [AGENTS.md](AGENTS.md) - engineering rules for this repository
- [CONTRIBUTING.md](CONTRIBUTING.md) - contribution expectations
- [docs/licensing.md](docs/licensing.md) - licensing posture and open decisions
- [docs/perforce-redistribution.md](docs/perforce-redistribution.md) - native redistribution constraints

## CI

CI currently validates repository structure, builds `B4U.Core` and `B4U.Perforce`, and runs the focused `B4U.Tests` suite. Native wrapper compilation and broader test coverage will expand alongside the rest of the source tree.

## License

No final public license has been selected yet. The current direction is to preserve future commercial optionality until native redistribution obligations are fully reviewed.
