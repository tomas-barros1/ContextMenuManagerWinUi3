# ContextMenuManagerWinUi3

A Windows context menu manager built with C#, WinUI 3, and .NET 11. This is an early-stage rewrite of [BluePointLilac's ContextMenuManager](https://github.com/BluePointLilac/ContextMenuManager), not yet a feature-complete replacement.

## Features

- Inspect shell commands and ShellEx handlers across common context-menu categories.
- Add, edit, enable, disable, and delete entries, with protection for essential opening commands.
- Export registry entries and automatically back them up before edits, visibility changes, and deletion.
- Inspect entries in Registry Editor, locate associated files, view file properties, and search the web.
- Manage shared submenu references and ExtendedSubCommandsKey child entries.
- Configure language and protection settings, access backups, and restart Explorer with confirmation.

## Build and test

Requires Windows and the .NET 11 SDK. The application targets Windows 10 build 19041 or later and publishes for x64.

```powershell
dotnet test ContextMenuManager.Tests/ContextMenuManager.Tests.csproj -c Release
dotnet build ContextMenuManager/ContextMenuManager.csproj -c Release
dotnet publish ContextMenuManager/ContextMenuManager.csproj -c Release -r win-x64 -p:SelfContained=true -o publish
```

Alternatively, open `ContextMenuManagerWinUi3.slnx` in a compatible Visual Studio installation. Close running copies before rebuilding their output directory.

## Safety and limitations

The application modifies the Windows registry and requires administrator privileges. Prefer disabling entries over deleting them. Backups are stored in `%LOCALAPPDATA%\ContextMenuManager\Backups`; importing a `.reg` file merges data and does not completely undo moved keys or newly added values.

Automated tests do not replace manual UI validation. See [ROADMAP.md](ROADMAP.md) for missing features and pending checks, and [the test documentation](ContextMenuManager.Tests/README.md) for coverage details.

## Releases

The GitHub Actions workflow runs tests, publishes the application, and builds an Inno Setup installer. Version tags (`v*`) also create GitHub releases.

## License

GNU General Public License version 3; see [LICENSE](LICENSE). This project includes adaptations of the original ContextMenuManager. Removing the legacy source directory does not remove the applicable license obligations.
