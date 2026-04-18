# CommandLog Tool

**ViewModel:** `CommandLogViewModel`  
**View:** `CommandLogView.axaml`  
**Icon:** `mdi-console-line`  
**Singleton:** Yes

Displays log of all Perforce commands executed by the application, including structured native warnings surfaced by the Perforce bridge.

---

## Overview

The CommandLog tool provides real-time visibility into all P4 commands executed by the application. Unlike P4V's basic log, it offers enhanced filtering, multi-select, detailed command inspection, and warning rows backed by Perforce-native warning envelopes instead of keyword guessing against command output.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `AllEntries` | `ObservableCollection<CommandLogEntry>` | All log entries |
| `VisibleEntries` | `ObservableCollection<CommandLogEntry>` | Filtered entries |
| `CommandSource` | `FlatTreeDataGridSource` | Grid data source |
| `SelectedEntry` | `CommandLogEntry?` | Selected log entry |
| `SelectedDetailText` | `string` | Detail text for selected entry |
| `TextFilter` | `string` | Filter by command/status/connection |
| `IsDetailsPanelExpanded` | `bool` | Details panel visibility |

---

## CommandLogEntry

| Property | Type | Description |
|----------|------|-------------|
| `Command` | `string` | P4 command executed |
| `Status` | `CommandStatus` | Running, Success, Error |
| `Duration` | `TimeSpan` | Execution time |
| `Connection` | `string` | B4UORT used |
| `Timestamp` | `DateTime` | When command started |
| `Output` | `string` | Command output/error |

---

## Features

### Display
- Real-time command logging with live status updates
- Status icons and colors (Running=blue, Success=green, Warning=amber, Error=red)
- Duration display
- Connection info
- Native warnings are shown in the entry detail under a dedicated `Warnings` section
- Global footer indicator appears while one or more commands are still running
- Footer indicator acts as a button that activates the Command Log tool

### Filtering
- Filter by command text
- Filter by status
- Filter by connection

### Selection
- Multi-select support
- Double-click toggles details panel
- Multi-line copy for selected entries

### Actions
- Copy command to clipboard
- Copy connection to clipboard
- Copy duration to clipboard
- Clear log entries

---

## Status Flow

```
Command starts
    â†’ Entry added with Status=Running, Duration=0
    â†’ UI shows spinning indicator

Command completes
    â†’ Status updated to Success/Error
    â†’ Duration calculated
    â†’ Output populated
    â†’ UI updates in-place
```

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â† | ICommandLogService | Receives command log events |
| â† | MainWindow footer | Shows active-running indicator and opens the tool on click |
| â†’ | IClipboardService | Copy operations |

---

## Service Integration

The tool receives events from `ICommandLogService`:

```csharp
public interface ICommandLogService
{
    void LogCommand(string command, string connection);
    void UpdateCommandStatus(Guid id, CommandStatus status, TimeSpan duration, string? output);
    IObservable<CommandLogEntry> CommandLogged { get; }
    IObservable<CommandLogEntry> CommandUpdated { get; }
}
```

---

## TODO / Planning

### Incomplete Features
1. **Real-time duration**: Duration for active command should show real-time accruing instead of just 0 until completion

### Future Enhancements
- Export log to file
- Command replay functionality
- Performance metrics/statistics view
