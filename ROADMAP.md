# Feature parity roadmap

Based on a static comparison with the former `ContextMenuManager-master` codebase before its removal. The initial findings were not verified by running the UI.

Implement and validate one step at a time. Each change must include tests and its own commit. Mark items complete only after implementation and verification; track pending manual checks explicitly.

## Already available

- Ten basic categories: files, folders, directories, folder background, desktop, drives, all objects, computer, recycle bin, and libraries.
- Listing shell entries and ShellEx handlers.
- Creating and deleting shell commands.
- Editing names, commands, icons, positions, and selected attributes.
- List filtering and English/Portuguese localization.

## Step 1 — Fixes and safety

- [x] Fix ShellEx visibility in `ContextMenuManager/Models/ShellEntry.cs` (now exposed through `SetVisibleAsync()`): enabling uses `ContextMenuHandlers`; disabling uses `-ContextMenuHandlers`. Logic extracted to `Services/ShellExVisibility.cs`, with five passing regression tests and a build without warnings/errors.
- [x] Protect the `open` verb when disabling or deleting entries.
- [x] Protect the shortcut opening handler: GUID `00021401-0000-0000-c000-000000000046`.
- [x] Add an essential-entry protection setting, enabled by default. Policy covered by 15 tests; Release build passed. Manual toggle and dialog validation remains pending.
- [ ] Validate enabling/disabling and persistence after reloading the list, using test entries.

## Step 2 — Backups and inspection tools

- [x] Export shell and ShellEx entries to `.reg` through a dedicated list button. Native export through `reg.exe`, using a temporary file and preserving the destination on failure. Five integration tests passed; the file picker and dialog still need manual validation.
- [x] Automatically back up entries before deletion. Export every affected tree before deleting any, including both ShellEx locations when present. Backup failure cancels deletion. Six integration tests passed; manual UI validation remains pending.
- [x] Extend automatic backups to all current UI edit actions and visibility changes. Failed exports block mutation; existing ShellEx destinations are also backed up. Unchanged visibility creates no backup. Twelve additional integration cases passed; manual UI checks remain pending.
- [x] Provide access to the backup folder from Settings. Manual Explorer launch validation remains pending.
- [x] Open the selected entry in Registry Editor through the More menu, for shell and ShellEx entries. Normalizes hive names, checks key existence, and uses LastKey with a separate Regedit instance. Actual window navigation requires manual validation.
- [x] Show the associated executable/DLL in File Explorer without executing it. Missing files produce an error. Path validation and Explorer launch arguments are covered by tests; actual selection requires manual validation.
- [x] Open the associated file's native properties dialog through the More menu using the `properties` shell verb. Seven tests cover request construction, native structure layout, and invalid paths; actual dialog display requires manual validation.
- [x] Search the web from the More menu using Google and the default browser. Queries include the entry title and, for ShellEx, its GUID when available. Nine tests cover encoding and query construction; browser launching requires manual validation. Configurable providers remain in Step 8.
- [x] Restart File Explorer from Settings with a confirmation explaining that Explorer windows and the taskbar will close briefly. Two tests cover stop/start order and failure handling; manual restart validation remains pending.

## Step 3 — Submenus and shared commands

The application detects `SubCommands`/`ExtendedSubCommandsKey`; it can inspect both and manage references to shared `CommandStore` commands, but cannot edit inline child entries yet.

- [x] Open the submenu indicator and list children referenced by `SubCommands` (resolved under `CommandStore`) or `ExtendedSubCommandsKey`. Eleven tests cover reference parsing and path resolution; registry-backed UI behavior still needs manual validation.
- [x] Manage `SubCommands` references by adding existing `CommandStore` commands and removing references without deleting shared command definitions. Eighteen tests cover ID parsing/serialization, path validation, and backup failure preserving the old value; manual registry/UI validation remains pending.
- [x] Manage `ExtendedSubCommandsKey` submenus with direct child entries and registry backups before mutations. Two integration tests cover CRUD and blocking changes when backups fail; manual registry/UI validation remains pending.
- [x] Add, edit, and remove direct `ExtendedSubCommandsKey` child entries. `SubCommands` items remain shared references and their definitions are managed in the later `CommandStore` task.
- [x] Fix ExtendedSubCommandsKey resolution to use the referenced key's `shell` children instead of treating its container/metadata as commands. Regression tests reproduce the previous container-deletion risk and verify sibling preservation. Full suite: 104 tests passed; Release build clean. Manual UI validation remains pending.
- [ ] Reorder child entries and insert separators.
- [x] Distinguish shared reference removal from command deletion: removal updates only the parent `SubCommands` list and leaves `CommandStore` entries intact.
- [ ] Provide `CommandStore` management.

## Step 4 — Common special menus

The current New Item button creates shell commands; it does not manage the Windows New submenu.

- [ ] Manage the **New** submenu (`ShellNew`), including file templates.
- [ ] Manage **Send to**, including shortcut creation and editing.
- [ ] Manage **Open with**.

## Step 5 — File types and analysis

- [ ] Add a category for `.lnk` shortcuts.
- [ ] Add a category for `.exe` executables.
- [ ] Add a category for UWP shortcuts.
- [ ] Add a category for unknown file types.
- [ ] Select a custom extension and load its associations.
- [ ] Manage menus by perceived type (`PerceivedType`).
- [ ] Manage menus by directory type.
- [ ] Analyze menus associated with a selected file or folder.
- [ ] Accept files/folders dropped into the application for analysis.
- [ ] Load a custom registry path.

## Step 6 — Advanced rules and extensions

- [ ] Manage drag-and-drop handlers (`DragDropHandlers` and their disabled counterparts).
- [ ] Manage extensions blocked by GUID.
- [ ] Identify extensions using GUID information dictionaries.
- [ ] Load UWP entries/rules not covered by basic shell/ShellEx enumeration.
- [ ] Include special rules for existing categories: folder customization, network drives, and recycle bin properties.
- [ ] Provide a catalog of predefined menus to add.
- [ ] Provide a dictionary-based advanced rule editor.
- [ ] Review permissions handling for protected keys; the original included TrustedInstaller-related support. Define a safe approach before porting this behavior.
- [ ] Complete entry attributes, including showing hidden entries as disabled where applicable.

## Step 7 — Other modules

- [ ] Manage the **Win+X** menu, groups, shortcuts, and ordering.
- [ ] Evaluate whether to port **Internet Explorer** menus — a low-priority legacy feature.

## Step 8 — Settings and maintenance

- [ ] Add an option to hide disabled entries.
- [ ] Add an always-on-top option.
- [ ] Add an option to show/hide file paths.
- [ ] Configure opening new Registry Editor/File Explorer instances.
- [ ] Configure the web search engine.
- [ ] Add CommandStore and Win+X settings after implementing those modules.
- [ ] Add application updates.
- [ ] Add dictionary management and updates.
- [ ] Evaluate support for the other languages available in the original.

## Comparison references

The main modules in the former codebase were:

- `Controls/ShellList.cs`, `ShellItem.cs`, `ShellExItem.cs`: categories, operations, and protection.
- `Controls/ShellSubMenuDialog.cs`, `ShellStoreDialog.cs`: submenus and shared commands.
- `Controls/ShellNewList.cs`, `ShellNewItem.cs`: the New submenu.
- `Controls/SendToList.cs`, `OpenWithList.cs`, `WinXList.cs`: special menus.
- `Controls/EnhanceMenusList.cs`, `DetailedEditList.cs`: catalog and advanced rules.
- `Controls/GuidBlockedList.cs`, `IEList.cs`: blocking and legacy menus.
- `Controls/Interfaces/`: export, registry navigation, files, and search.
- `Controls/AppSettingBox.cs`, `ExplorerRestarter.cs`: settings and Explorer restart.
- `Methods/GuidInfo.cs`, `UwpHelper.cs`, `Updater.cs`, `WinXHasher.cs`: supporting services.
- `Properties/Resources/Texts/`: GUID, rule, and UWP entry dictionaries.
- `Properties/Resources/ShellNew/`: file templates.

These paths are historical references; the legacy folder was removed as requested. Retrieve the original source and respect its license when adapting its code or resources in the future.
