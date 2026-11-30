# Regression tests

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
