# B4U External Tools Probe

`B4U.ExternalToolsProbe` is a diagnostic executable intended to be wired as a B4U external tool target.
It validates substituted arguments and exits non-zero when values are missing, inconsistent, or do not match expectations.

## Build

```powershell
dotnet build src\B4U.ExternalToolsProbe\B4U.ExternalToolsProbe.csproj -nologo
```

The build output includes:

- `B4U.ExternalToolsProbe.dll`: the executable target used by the sample definition.
- `external-tool.png`: custom icon used to validate B4U external-tool icon overrides.
- `b4u-external-tool-probe.sample.json`: ready-to-import settings snippet for a Debug build from this checkout.

## Example B4U External Tool Arguments

```text
--context any --depot-files %d --local-files %f --changelist %c --pending %p --submitted %s --user %u --client $c --port $p --workspace-root $r --revision %r --percent-literal %% --dollar-literal $$ --expect-percent-literal % --expect-dollar-literal $ --emit-json C:\temp\b4u-external-tools-probe-report.json
```

The `any` context records every supplied token without requiring tokens that are not available in a given launch surface.
For targeted validation, replace it with one of:

| Context | Required values |
|---|---|
| `submit-override` | changelist, pending, user, client, port |
| `opened-files` / `shelved-files` / `file-selection` | depot files, local files, user, client, port |
| `pending-changelist` | changelist, pending, user, client, port |
| `submitted-change` | changelist, submitted, user, client, port |
| `depot-tree` / `history-grid` | depot files, user, client, port |

Use `--force-success` to exit `0` even when validation reports errors, or `--force-failure` to force a non-zero result.
Those switches are useful when testing submit override replacement versus submit-on-success flows.

## Ready-to-import snippet

After building, use `bin\Debug\net11.0\b4u-external-tool-probe.sample.json` as a template.
Copy the `Tools[0]` object into your `externaltoolsettings.json` and adjust the `Arguments` and `IconPath` values if your repo location or build configuration differs.

## Exit codes

- `0`: Validation passed.
- `2`: Validation failed (one or more probe errors).
- `1`: Invalid probe command usage.
