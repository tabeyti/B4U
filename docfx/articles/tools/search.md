# Search Tool

**ViewModel:** `SearchToolViewModel`  
**View:** `SearchToolView.axaml`  
**Icon:** `mdi-magnify`  
**Singleton:** Yes

Search for changelists within a range.

---

## Overview

The Search tool allows users to search for changelists by number range and optionally filter by file path. Results populate the History tool for viewing.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `StartCL` | `string` | Start of CL range |
| `EndCL` | `string` | End of CL range |
| `FilePathQuery` | `string` | Optional file path filter |
| `SelectedItem` | `object?` | Selected search result |

---

## Features

### Search Criteria
- CL range (start to end)
- Optional file path filtering
- Results limited by configured max

### Results
- Passes explicit changelist results to `HistoryToolViewModel`
- Automatically brings History tool to visibility
- Results displayed in History tool grid

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| â†’ | History | Supplies explicit changelist results to the History tool |
| â†’ | PerforceService | Executes search queries |
| â†’ | History | Brings to visibility to show results |

---

## Data Flow

```
User enters search criteria
    â†’ SearchCommand executed
    â†’ p4 changes -l path@start,end
    â†’ HistoryToolViewModel.ShowChangelistResultsAsync(...)
    â†’ History tool activated
    â†’ History tool displays results
```

---

## Future Enhancements
- Search by description text
- Search by user
- Advanced search filters (date range, action type)
- Saved searches
