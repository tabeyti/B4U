# Quick Start

## Get B4U

[Download for Windows x64](https://github.com/tabeyti/B4U/releases/latest/download/B4U-win-x64.zip) and get the [matching SHA-256 file](https://github.com/tabeyti/B4U/releases/latest/download/B4U-win-x64.zip.sha256). Compare its hash with `Get-FileHash -Algorithm SHA256 .\B4U-win-x64.zip` in PowerShell. Extract the entire ZIP and run **B4U.exe** from the extracted folder.

You can also [build from source](https://github.com/tabeyti/B4U#build-from-source). Linux requires a local native build.

To check your installed version, open **Settings** and look in the upper-right corner. You can select and copy the version for a bug report. Local builds without a release version show `0.0.0-dev`.

## Before You Start

- Make sure you have valid Perforce access (server, user, and workspace/client).
- If you already use P4V, keep it installed so B4U can import connections and custom tools.

## First Launch

On first launch, B4U opens onboarding. The default flow is:

1. Welcome
2. Connection setup
3. External tools
4. Settings import
5. Appearance
6. Finish

You can skip onboarding to explore the interface offline and reopen it from the header help action. To complete the wizard and use connected tools, activate a Perforce connection.

## Step 1: Set Up A Connection

1. Open the `Connection` step.
2. Use `Import P4V Connections` if you already have P4V configured.
3. Or add a connection manually (server, user, workspace/client).
4. Test and activate the connection you want to use now.

Expected result: you have one active connection and can browse depot/workspace data.

## Step 2: Import External Tools (Optional)

1. Open the `External Tools` step.
2. Use `Import P4V Custom Tools` to bring over your existing custom tools.
3. Add or edit tools as needed.

Expected result: your common custom actions are available in B4U menus and tool surfaces.

## Step 3: Import Diff/Merge Defaults (Optional)

1. Open the `Settings Import` step.
2. Use `Import P4 Diff/Merge Settings`.
3. Confirm import summary.

Expected result: diff/merge behavior starts closer to your existing setup.

## Step 4: Choose Appearance (Optional)

1. Open the `Appearance` step.
2. Use `Appearance` to choose the theme, compact mode, and font scale.
3. Use `Animation` to choose and tune the top bar background.

Aquatic, Desert, Dusk, and Night Sky use a solid highlight and matching text color for selected list items, including the theme picker.

Expected result: B4U starts with your preferred visual theme and top bar animation.

## Step 5: Open Core Help Pages

From onboarding, open:

- `Quick Start`
- `Tools Guide`
- `Features Guide`

Or use these links directly:

- [Tools Overview](tools/README.md)
- [Features And Settings](features/README.md)
- [B4U vs P4V](b4u-vs-p4v.md)

## Step 6: Run A Minimal Daily Workflow

1. Open [Nav](tools/nav.md) and verify depot/workspace visibility.
2. Open [Pending](tools/pending.md) and check your changelists.
3. Open a file diff in [Diff](tools/diff.md).
4. Run a small Perforce action and verify it in [Command Log](tools/command-log.md).

Expected result: core tool loop is working with your active connection.

## Common First-Day Issues

- Connection fails: check server/user/client values and ticket/trust state.
- No files or wrong workspace: verify active workspace/client.
- Imported tools missing: reopen External Tools and re-import from P4V.
- Unexpected command failure: inspect [Command Log](tools/command-log.md) output first.

## Next Steps

- [Pending Tool](tools/pending.md)
- [Resolve Tool](tools/resolve.md)
- [Troubleshooting](troubleshooting/README.md)
