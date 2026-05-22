# Merge & Copy Tool

Merge & Copy is B4U's branch-integration workspace. It combines branch spec management with integration operations so you can inspect, prepare, and run branch work in one place.

## When To Use It

- Browse and maintain branch specs.
- Preview pending integration direction before executing operations.
- Run merge/copy/integrate workflows and then resolve results.

## Open The Tool

- Open `Merge & Copy` from the tool sidebar.
- Open from branch/integration entry points in related workflows.
- Keep it docked near Resolve and Command Log for operational runs.

## What You See

| Area | Purpose |
|------|---------|
| Branch list | Branch specs with owner/description/update metadata |
| Filters | Name filter and "my branches" scoping |
| Detail panel | Selected branch spec details and editable mappings |
| Operation actions | Branch diff, branch spec actions, and integration workflow controls |

## Common Tasks

### Find A Branch Spec

1. Open Merge & Copy.
2. Filter by branch name or owner.
3. Select the spec and review mappings in the detail panel.

### Create Or Edit A Branch Spec

1. Start a new spec or select an existing one.
2. Edit mappings and metadata.
3. Save and refresh to confirm server state.

### Prepare Integration Work

1. Select the source branch spec context.
2. Review direction and pending state.
3. Execute integration actions and continue in [Resolve](resolve.md) if conflicts appear.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Branch specs and integrate workflows across separate surfaces | Unified Merge & Copy tool | Branch setup and operation execution stay in one workflow |
| External context for diffing/inspection | Integrated branch/diff workflow | Faster preflight checks before execution |
| Mixed modal flows | Docked tool model | Better continuity with Resolve and Command Log |

## Tips

- Validate branch mappings before running large integrations.
- Keep Command Log visible during long-running operations.
- Use branch filtering aggressively on servers with many specs.

## Limitations

- Some advanced branch workflows may still need P4V or CLI fallback.
- Performance and clarity depend on branch-spec quality and scope.
- Server permissions and depot model (classic vs stream) affect available operations.

## Related Help

- [Branches](branches.md)
- [Resolve Tool](resolve.md)
- [Working Across Branches](../workflows/branching.md)
