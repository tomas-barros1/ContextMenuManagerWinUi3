# Regression tests

## Settings initialization regression

The crash log showed Settings navigation failing in `LoadLanguages`: assigning
`SelectedItem` raised `OnLanguageChanged` during page construction, which sent an
empty System default tag to MRT's `PrimaryLanguageOverride` setter and threw.
The handler now ignores initialization events and only saves explicit user changes
for the next launch. Returning to System default removes the saved override; it
never passes an empty language tag to MRT.

Three source-contract tests guard initialization order, deferred language changes,
and the startup nonempty check. They do not instantiate WinUI. Manual validation
is still required: open Settings with System default selected, leave and reopen it,
choose English, restart, then select System default and restart again. Opening
Settings alone must not modify the saved language or display the restart notice.

## Window and toolbar icon checks

Three configuration tests verify the ICO image ranges, build/publish asset copying,
and the explicit `AppWindow.SetIcon` call. Two XAML contract tests verify that the
Add and Refresh buttons have explicit 40px bounds, zero padding, and 16px vector
icons instead of font glyphs. Refresh uses a `Path` with `Stretch="Uniform"`
to fit the entire geometry into its 16px bounds; the previous `PathIcon` clipped
the arrow because the geometry extended beyond that viewport. Its fill follows
the button foreground. These checks do not validate rendered appearance.

Manual checks: launch the newly built executable (not an older installed copy),
verify the title bar/taskbar icon, and inspect Add/Refresh at 100%, 150%, and 200%
display scaling in both themes. Check that both buttons still invoke their actions.
The published output must contain `Assets/ContextMenuManager.ico`.

Requires Windows and the .NET 11 SDK or later.

```powershell
dotnet test ContextMenuManager.Tests/ContextMenuManager.Tests.csproj
dotnet build ContextMenuManager/ContextMenuManager.csproj
```

Tests compile the same services used by the application without starting WinUI.
Registry tests use only unique GUID subkeys under
`HKCU\Software\ContextMenuManager.Tests`, removed after each test.
They do not modify real context menus or require administrator privileges.

## ShellEx

Five cases cover enabling, disabling, repeating the current state, and a
disable/enable round trip. They also verify persistence by reopening keys,
preservation of values, types, and subkeys, and removal of the previous location.

All five cases failed with the original inverted logic and passed after the fix.
Automated validation does not replace manual UI testing.

## Essential-entry protection

Fifteen cases cover safe configuration defaults, case-insensitive `open`
identification, protection of the shortcut opening GUID, allowing ordinary entries,
the blocking message, and explicitly disabling protection.
They do not change real settings or essential Windows entries.

The policy is enforced in the model before disabling or deleting. Manual UI
validation is still required: persistence of the Settings option, blocking
messages, and checkbox state restoration after a rejected operation.
Do not test deletion of real essential entries.

## Registry export

Five tests run Windows `reg.exe` against unique HKCU keys and temporary files.
They verify Unicode, value types, subkeys, successful replacement, preservation
of an existing backup when the key is missing, and failure when the destination
directory does not exist. Keys and files are removed afterward.
No `.reg` files are imported.

Pending manual validation: export a shell entry and a ShellEx entry from the UI,
cancel the picker, and verify the message/path after saving. Importing a `.reg`
file merges data into the registry; it is not a complete state restoration.

## Automatic deletion backups

Six integration tests cover backing up both ShellEx locations before deletion,
preserving all keys when a later export fails, an unusable backup directory,
unique snapshots across repeated deletions, duplicate paths, and empty input.
Only disposable HKCU keys and temporary directories are modified.

Application backups are stored under
`%LOCALAPPDATA%\ContextMenuManager\Backups\<UTC timestamp>-<GUID>`.
Each snapshot includes numbered `.reg` files and English restoration instructions.
Completed exports are retained if a later export or deletion fails. Deletion is
not transactional: a deletion failure can leave some keys deleted, but all
exports must succeed before any deletion begins.

Pending manual validation: delete a disposable entry through the UI, inspect its
backup, and open the backup folder from Settings. Protection checks run before
backup/deletion.

## Edit and visibility backups

Twelve additional integration cases cover original values being exported before
edits, backup failures blocking mutation, mutation failures retaining snapshots,
ShellEx moves with existing or absent destinations, no-op visibility requests,
and failed visibility backups preserving both locations.

All current UI edit actions use `EditWithBackupAsync`; visibility changes use
`SetVisibleAsync`. ShellEx moves include an existing destination in the snapshot
because the move may overwrite its values. Snapshot instructions warn that
importing the original key does not remove a newly created counterpart.

Pending manual checks: edit a disposable entry's name, command, icon, position,
and attributes; toggle disposable shell/ShellEx entries; inspect each snapshot;
verify failed backups leave UI state consistent. No-op visibility requests should
not produce snapshots during list loading.

## Entry inspection

Nineteen cases cover registry hive normalization, invalid paths, missing registry
keys, missing associated files, and Explorer selection arguments with spaces,
commas, ampersands, and Unicode. Tests do not launch Registry Editor or Explorer,
and do not modify Registry Editor's LastKey setting.

Manual validation remains required: use the More menu on shell and ShellEx entries,
including disabled handlers; verify Registry Editor selects the requested key
with another instance already open; verify Explorer selects rather than executes
the associated file. Confirm missing-file errors and that shell editing remains
available under the Edit entry submenu while ShellEx editing remains hidden.

Registry navigation updates the current user's Registry Editor LastKey preference
and launches a separate instance using `/m`. It does not modify the selected entry.

## File properties and web search

Seven properties tests check the native request's `properties` verb, owner window,
flags, structure layout, and rejection of missing files/directories. No valid
request is sent to the Windows shell during testing.

Nine web-search tests check HTTPS, the fixed Google host, query encoding (including
ampersands, fragments, quotes, and Unicode), optional handler GUIDs, and empty
input. No browser is opened and no network request is made by these tests.

Manual validation remains required: open file properties for shell and ShellEx
entries, close the dialog, and verify missing-file errors. Search ordinary entries
and ShellEx handlers and check the resulting query in the default browser. Clicking
Search the web sends the displayed entry title and optional GUID to Google; file
paths and commands are not separately added to the query. A title may itself
contain identifying information. Search-provider settings are a later task.

## Restart File Explorer

Two tests cover stopping Explorer before starting it and not starting it if the stop step fails. The tests do not restart the current Windows shell.

Pending manual validation: use Settings to restart Explorer, confirm the warning, and verify that the taskbar and Explorer return. Cancel once to verify no restart occurs.

## Shell submenus

Eleven tests cover semicolon-delimited `SubCommands` identifiers, duplicate and
empty references, relative `ExtendedSubCommandsKey` paths, and hive-qualified
paths. These tests do not read or modify Windows command registrations.

Pending manual validation: open a submenu that uses `SubCommands` and one that
uses `ExtendedSubCommandsKey`; verify child names and commands appear, missing
references show an empty-state message, and no registry values change.

`SubCommands` management adds references to existing `CommandStore` entries and
removes references from the parent list. Every change backs up the parent entry
first; a failed backup leaves the reference list untouched. `ExtendedSubCommandsKey`
children can be added, edited, and removed with their affected registry tree backed
up before each change. Twenty tests cover ID parsing/serialization, path validation,
CRUD backups, and backup failure behavior. Manual validation remains required: add,
edit, and remove disposable child entries through the UI, inspect their backups, and
confirm that shared `CommandStore` keys stay unchanged when references are removed.

### Extended submenu safety regression

`ExtendedSubCommandsKey` references a class key; its commands are stored under
that key's `shell` subkey. Resolution must append `shell` consistently for listing,
creation, editing, deletion, and backups. Earlier fixtures incorrectly placed
commands directly under the referenced key and have been corrected.

Two registry integration regressions reproduce the real layout: listing/deleting
a child must preserve siblings and metadata, and the `shell` container itself
must not be exposed/deleted as a child. Both tests failed before the fix. Two
additional path cases cover trailing separators and separator-only input.
These tests use disposable HKCU keys only. Manual Explorer/UI validation remains
pending; this review does not establish that all submenu operations are safe.
