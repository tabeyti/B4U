# Swarm Issues

Use this page when review listings, threads, or review actions fail or appear stale.

## Common Signs

- Review list fails to load.
- Review details do not match expected state.
- Comment/reaction/vote actions fail.

## Recovery Steps

1. Verify Swarm endpoint and auth configuration.
2. Refresh the review listing and target review.
3. Check [Command Log](../tools/command-log.md) for HTTP request and response details.
4. Retry action on a narrow test case.
5. If needed, open the same review in Swarm web to confirm server-side state.

## Diagnostic Data To Capture

- Timestamp and review ID.
- Request path and status code from Command Log.
- Error payload text.
- Active connection/workspace context.

## Related Help

- [Code Review Tool](../tools/code-review.md)
- [Swarm Integration](../features/swarm.md)
- [Logs and Diagnostics](logs.md)
