# Sync Feature Design Document

## Overview

This document outlines the implementation plan for syncing functionality in B4U:

- **Get Latest**: Quick sync to head revision
- **Get Revision Dialog**: Advanced sync with revision specifiers
- **Progress Tracking**: Real-time progress feedback
- **Status Updates**: Automatic refresh of file statuses after sync

---

## Planned Features

### Get Latest
- Context menu action in Nav, Pending (opened files)
- Syncs selected files/folders to `#head`
- Updates out-of-date indicators after completion

### Get Revision Dialog
- Changelist specifier
- Revision number specifier
- DateTime specifier (later)
- Label specifier (later)
- Force option
- Safe update option
- Preview mode

---

## Context Menu Integration

| Tool | Actions |
|------|---------|
| Nav | Get Latest, Get Revision... |
| History | Get Revision... (with CL pre-filled) |
| Change Details | Get This Revision |
| Pending (Opened Files) | Get Latest, Get Revision... |

---

## Progress Tracking

P4V-style progress behavior:
1. **Scanning**: Indeterminate progress while calculating changes
2. **Deleting**: Removing files to be replaced
3. **Transferring**: "Copying X of Y files" with determinate progress

Uses P4 API ClientProgress callbacks for native progress support.

---

## Architecture

### Components
- `ISyncService` / `SyncService` - Sync operation interface
- `GetRevisionDialogViewModel` - Dialog VM
- `SyncRecord` - Per-file sync result
- `SyncProgress` - Progress tracking

### Post-Sync Updates
- Update out-of-date indicators in Nav
- Update file statuses in Pending
- Refresh affected tool views

---

## Implementation Status

**Status**: Planned - Not yet implemented

### MVP Tasks
1. Create `SyncRecord` type
2. Add `SyncAsync` to PerforceServiceExtensions
3. Add `SyncWorkflowService` sync methods
4. Context menu integration
5. GetRevisionDialog (basic)
6. Status refresh after sync

### Later Date
- Native ClientProgress support
- DateTime/Label specifiers
- Enhanced progress UI
