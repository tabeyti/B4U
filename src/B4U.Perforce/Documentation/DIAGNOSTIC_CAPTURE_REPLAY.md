# Diagnostic Capture and Replay

B4U can capture service-boundary traffic from a user environment and replay it in a dev environment. The first supported boundaries are Perforce commands and Swarm HTTP calls.

## Capture

Set `B4U_DIAGNOSTIC_CAPTURE_DIR` before launching B4U on the user machine:

```powershell
$env:B4U_DIAGNOSTIC_CAPTURE_DIR = "C:\Temp\b4u-repro-001"
.\B4U.exe
```

Reproduce the issue, close the app, and transfer the capture directory to the dev machine. The directory contains:

- `perforce\*.json`: ordered Perforce command results.
- `swarm\*.json`: ordered Swarm API responses.

Captured Perforce command text redacts password arguments. Perforce and Swarm response bodies are captured as returned because bugs often depend on exact server payloads. Treat captures as sensitive project data.

## Replay

Set `B4U_DIAGNOSTIC_REPLAY_DIR` before launching B4U in the dev environment:

```powershell
$env:B4U_DIAGNOSTIC_REPLAY_DIR = "C:\Temp\b4u-repro-001"
dotnet run --project src\B4U\B4U.csproj
```

Run the same workflow. Perforce and Swarm calls are satisfied from the transferred capture in sequence. The existing command log still records replayed calls, so mismatches and failures remain visible while debugging.

## Scope

This mode is intended for read-heavy UI reproduction and service response diagnostics. It does not yet snapshot arbitrary local workspace files, external tool output, or destructive write side effects. For bugs involving local file contents, add a targeted workspace-file snapshot to the capture rather than broad filesystem mirroring.
