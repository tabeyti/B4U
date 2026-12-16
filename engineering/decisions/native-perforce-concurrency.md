# Native Perforce Concurrency

## Decision

The native Perforce transport uses a bounded worker set and bounded, reusable handle pools keyed by port, user, client, and output mode. Tagged and raw commands use separate keys. Requests may overlap across different keys and, while capacity remains, within the same key.

Current limits are hardware-aware with 2–4 workers, at most 4 live handles per key, and at most 8 live handles overall. The exported native entry points remain synchronous, so managed callers currently wrap them without changing the interop API.

## Why

B4U legitimately fans out work when refreshing tools, loading pending-change details, and querying file state. A single native worker previously serialized that work even when managed operations were concurrent.

Bounding both workers and handles permits useful overlap without creating an unbounded number of Perforce sessions.

## Safety Properties

- Cancelled in-flight requests discard their handle instead of returning it to the pool.
- Native callback shutdown stops new callbacks and waits for in-flight callbacks to finish.
- Late or invalid managed callbacks are ignored, and callback exceptions do not cross the native boundary.
- Common argument, callback, request-registration, cancellation, and result handling is centralized in the managed pool wrapper.

## Consequences

- Queue, acquisition, and execution timing remain important observability signals.
- Blocking native entry points still consume a managed thread while a request runs.
- Concurrency and cancellation behavior require native and live-infrastructure validation in addition to unit tests.

## Primary Code

- `native/pool.cpp`
- `native/json_user.cpp`
- `src/B4U.Perforce/Native/PerforceConnection.cs`
- `src/B4U.Perforce/PerforceService.cs`
