# Native Perforce Bridge

This folder is the source of truth for the native Perforce bridge used by `B4U.Perforce`.

## What Lives Here

- **Source files**: `perforce_native.cpp`, `json_user.cpp`, `pool.cpp`, etc.
- **Build output**: `perforce_native.dll` / `perforce_native.pdb` on Windows, `libperforce_native.so` on Linux
- **Build scripts**: `setup.ps1`, `build.ps1`

## Quick Start

### Windows

For a normal Windows x64 build, run `.\scripts\windows-runtime.ps1` from the repository root. This uses the checked-in bridge and verifies the native runtime and notices. See [native provenance](../engineering/development/native-distribution.md).

For an isolated release rebuild, install Visual Studio with the C++ workload and run the following from the repository root.

```powershell
.\native\rebuild-windows.ps1
```

This verifies and extracts the two pinned archives under `.scratch/native-build`. The output stays there for comparison. The older setup and build scripts below support existing developer environments with locally configured vcpkg dependencies.

### Linux

```bash
# First time: install system packages, download P4API, and fetch docs
bash ./native/setup.sh --perforce-release-version r25.2

# Build the native shared library
bash ./native/build.sh

# Then build the managed solution
dotnet build B4U.slnx -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

## Dependencies

The older development scripts use these locations:

| Dependency | Location | Installed By |
|------------|----------|--------------|
| vcpkg (OpenSSL, curl, sqlite3) | `$env:USERPROFILE\vcpkg` | `setup.ps1` |
| P4API SDK | `$env:USERPROFILE\.ugs-native\p4api-3148719-ssl35` | `setup.ps1` |
| Linux P4API SDK | `$HOME/.b4u-native/p4api` | `setup.sh` |
| Swarm HTML docs | `<repo>\tmp\swarm_html` | `setup.ps1` |
| P4V HTML docs | `<repo>\tmp\p4v_html` | `setup.ps1` |

### Prerequisites

- **Visual Studio 2022** with C++ workload
- **Git** (for vcpkg clone)
- **PowerShell 5.1+** or **PowerShell Core**
- **Linux**: `g++`, `pkg-config`, `libssl-dev`, `libcurl4-openssl-dev`, `curl`, `tar`, `unzip`

## Scripts

### `setup.ps1`

One-stop setup for all native dependencies:

```powershell
# First-time setup with P4API download
.\setup.ps1 -P4ApiUri "<url-to-p4api-archive>"

# Use a specific Helix release (used for default P4API/doc URLs)
.\setup.ps1 -PerforceReleaseVersion "r25.2"

# Force reinstall
.\setup.ps1 -Force

# Custom paths
.\setup.ps1 -VcpkgRoot "D:\tools\vcpkg" -P4ApiRoot "D:\tools\p4api"
```

### `build.ps1`

Compiles the native bridge:

```powershell
# Release build (default)
.\build.ps1

# Debug build
.\build.ps1 -Configuration Debug

# Custom dependency paths
.\build.ps1 -VcpkgRoot "D:\tools\vcpkg" -P4ApiRoot "D:\tools\p4api"
```

### `setup.sh`

Linux-native setup for the native bridge:

```bash
# Default Linux setup
./setup.sh

# Use a specific Helix release
./setup.sh --perforce-release-version r25.2

# Skip HTML docs while iterating on native builds
./setup.sh --skip-docs

# Custom P4API path or archive
./setup.sh --p4api-root "$HOME/.cache/b4u/p4api" --p4api-uri /path/to/p4api.tgz
```

### `build.sh`

Compiles the Linux shared library:

```bash
# Release build (default)
./build.sh

# Debug build
./build.sh --configuration Debug

# Custom dependency path
./build.sh --p4api-root "$HOME/.cache/b4u/p4api"
```

## Project Relationship

`B4U.Perforce` links directly to the native artifacts:

- `..\native\perforce_native.dll`
- `..\native\perforce_native.pdb`
- `../native/libperforce_native.so`

These are copied into the managed output under `Native/`. The app now resolves the correct platform-specific filename at startup before any `DllImport("Native/perforce_native")` call executes.

## Why This Layout

The repo-root `native/` folder owns the native bridge source and build artifacts. Dependencies live outside the repo to:

- Avoid committing large binary SDKs
- Allow shared dependencies across projects
- Keep the repository lightweight

## Native Modules

The bridge is now split into focused modules:

- `perforce_native.cpp`: exported `extern "C"` entry points only
- `perforce_native_shared.*`: shared includes and common helper functions
- `json_user.*`: `JsonUser`, `JsonProgress`, and JSON output helpers
- `single_connection.*`: legacy `p4_open`, `p4_run`, `p4_close` path
- `pool.*`: concurrent request queue, bounded worker set, per-key handle pools, and cancellation handling
- `ticket_utils.*`: `p4_get_ticket` helper

This keeps the export surface thin and isolates connection-pool behavior from the JSON/output plumbing.

## Deprecated Scripts

The following scripts are kept for reference but are **superseded** by `setup.ps1` and `build.ps1`:

- `build.bat` → use `build.ps1`
- `setup.bat` → use `setup.ps1`
- `fetch-openssl.ps1` → fetches the x64 OpenSSL 3.5 development files
- `fetch-p4api.ps1` → P4API download integrated into `setup.ps1`

## Next Work

The true concurrent connection-pool refactor is now in place. The next logical work items are telemetry for queue/handle timing and any managed-side async cleanup that becomes worthwhile after measuring real request overlap.
