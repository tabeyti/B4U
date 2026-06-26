# Resolving Conflicts

Use this workflow when sync/integrate operations leave files requiring resolve decisions.

## Typical Flow

1. Open [Resolve](../tools/resolve.md).
2. Review the conflict queue.
3. Inspect each file and choose resolve strategy.
4. Verify results in [Diff](../tools/diff.md).
5. Submit once all conflicts are resolved.

## Step-by-Step

1. Refresh resolve items after sync/merge/copy operations.
2. Group and sort conflicts to handle high-risk files first.
3. Use your configured diff/merge tools for detailed inspection.
4. Apply resolve decisions file-by-file or in safe batches.
5. Re-open key files in Diff to verify output before submit.

## Safety Notes

- Do not mass-accept unresolved files without inspection when changes are non-trivial.
- Use small batches for high-risk merges so rollback is easier.

## Related Help

- [Resolve Tool](../tools/resolve.md)
- [Diff Tool](../tools/diff.md)
- [Troubleshooting Commands](troubleshooting.md)
