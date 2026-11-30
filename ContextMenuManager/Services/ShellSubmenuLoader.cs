namespace ContextMenuManager.Services;

public sealed record ShellSubmenuEntry(string Title, string RegistryPath, string Command, bool IsSharedReference);

/// <summary>Reads the child commands referenced by a shell menu entry.</summary>
public static class ShellSubmenuLoader
{
    private const string CommandStorePath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";
    private static readonly string[] RegistryHives =
    {
        "HKEY_CLASSES_ROOT", "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE", "HKEY_USERS",
        "HKEY_CURRENT_CONFIG", "HKCR", "HKCU", "HKLM", "HKU", "HKCC",
    };

    public static IReadOnlyList<ShellSubmenuEntry> Load(string parentPath, bool isShellEx)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentPath);
        if (isShellEx) return Array.Empty<ShellSubmenuEntry>();

        List<ShellSubmenuEntry> entries = new();

        string? subCommands = RegistryEx.GetValue(parentPath, "SubCommands")?.ToString();
        foreach (string commandId in ParseCommandIds(subCommands))
        {
            string path = $@"{CommandStorePath}\{commandId}";
            entries.Add(LoadEntry(path, isSharedReference: true, fallbackTitle: commandId));
        }

        string? extendedKey = RegistryEx.GetValue(parentPath, "ExtendedSubCommandsKey")?.ToString();
        if (!string.IsNullOrWhiteSpace(extendedKey))
        {
            string path = ResolveExtendedSubCommandsPath(extendedKey);
            using Microsoft.Win32.RegistryKey? key = RegistryEx.GetRegistryKey(path);
            if (key != null)
            {
                foreach (string childName in key.GetSubKeyNames())
                    entries.Add(LoadEntry($@"{path}\{childName}", isSharedReference: false, childName));
            }
        }

        return entries;
    }

    public static string GetExtendedSubCommandsPath(string parentPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentPath);
        string? value = RegistryEx.GetValue(parentPath, "ExtendedSubCommandsKey")?.ToString();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("The entry does not reference an ExtendedSubCommandsKey.");
        return ResolveExtendedSubCommandsPath(value);
    }

    public static async Task AddExtendedChildAsync(string parentPath, string keyName,
        string title, string command, string? backupDirectory = null)
    {
        string containerPath = GetExtendedSubCommandsPath(parentPath);
        keyName = ValidateChildKeyName(keyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        string childPath = $@"{containerPath}\{keyName}";
        using (RegistryEx.GetRegistryKey(containerPath) ?? throw new IOException($"Key not found: {containerPath}")) { }
        using (Microsoft.Win32.RegistryKey? existing = RegistryEx.GetRegistryKey(childPath))
        {
            if (existing != null)
            throw new InvalidOperationException($"An entry named '{keyName}' already exists.");
        }

        await RegistryBackup.ExecuteAsync(new[] { containerPath },
            backupDirectory ?? RegistryBackup.DefaultDirectory, "submenu child addition", () =>
            {
                using Microsoft.Win32.RegistryKey parent = RegistryEx.GetRegistryKey(containerPath, writable: true)
                    ?? throw new IOException($"Cannot open: {containerPath}");
                using Microsoft.Win32.RegistryKey child = parent.CreateSubKey(keyName, writable: true);
                child.SetValue("MUIVerb", title.Trim());
                using Microsoft.Win32.RegistryKey childCommand = child.CreateSubKey("command", writable: true);
                childCommand.SetValue(string.Empty, command.Trim());
            });
    }

    public static async Task UpdateExtendedChildAsync(string parentPath, string keyName,
        string title, string command, string? backupDirectory = null)
    {
        string containerPath = GetExtendedSubCommandsPath(parentPath);
        keyName = ValidateChildKeyName(keyName);
        string childPath = $@"{containerPath}\{keyName}";
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        using (RegistryEx.GetRegistryKey(childPath) ?? throw new IOException($"Key not found: {childPath}")) { }

        await RegistryBackup.ExecuteAsync(new[] { childPath },
            backupDirectory ?? RegistryBackup.DefaultDirectory, "submenu child edit", () =>
            {
                RegistryEx.SetValue(childPath, "MUIVerb", title.Trim());
                RegistryEx.SetValue($@"{childPath}\command", string.Empty, command.Trim());
            });
    }

    public static async Task DeleteExtendedChildAsync(string parentPath, string keyName, string? backupDirectory = null)
    {
        string containerPath = GetExtendedSubCommandsPath(parentPath);
        keyName = ValidateChildKeyName(keyName);
        string childPath = $@"{containerPath}\{keyName}";
        using (RegistryEx.GetRegistryKey(childPath) ?? throw new IOException($"Key not found: {childPath}")) { }
        await RegistryBackup.DeleteAsync(new[] { childPath }, backupDirectory ?? RegistryBackup.DefaultDirectory);
    }

    public static IReadOnlyList<ShellSubmenuEntry> LoadCommandStore()
    {
        using Microsoft.Win32.RegistryKey? key = RegistryEx.GetRegistryKey(CommandStorePath);
        if (key == null) return Array.Empty<ShellSubmenuEntry>();

        return key.GetSubKeyNames()
            .Select(id => LoadEntry($@"{CommandStorePath}\{id}", isSharedReference: true, id))
            .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public static async Task UpdateSubCommandsReferencesAsync(
        string parentPath, IEnumerable<string> commandIds, string? backupDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentPath);
        ArgumentNullException.ThrowIfNull(commandIds);

        string[] ids = commandIds.Select(ValidateCommandId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string? previous = RegistryEx.GetValue(parentPath, "SubCommands")?.ToString();
        string? updated = ids.Length == 0 ? null : string.Join(';', ids);
        if (string.Equals(previous, updated, StringComparison.Ordinal)) return;

        await RegistryBackup.ExecuteAsync(new[] { parentPath },
            backupDirectory ?? RegistryBackup.DefaultDirectory,
            "submenu reference change",
            () =>
            {
                if (updated == null) RegistryEx.DeleteValue(parentPath, "SubCommands");
                else RegistryEx.SetValue(parentPath, "SubCommands", updated);
            });
    }

    public static IReadOnlyList<string> ParseCommandIds(string? value) =>
        (value ?? string.Empty)
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(IsSafeCommandId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static string SerializeCommandIds(IEnumerable<string> commandIds)
    {
        ArgumentNullException.ThrowIfNull(commandIds);
        return string.Join(';', commandIds.Select(ValidateCommandId)
            .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Resolves the child-command container, not the referenced class key itself.</summary>
    public static string ResolveExtendedSubCommandsPath(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string path = value.Trim().Trim('\\');
        if (path.Length == 0) throw new ArgumentException("The referenced registry key is empty.", nameof(value));
        if (RegistryHives.Any(hive => path.Equals(hive, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(hive + "\\", StringComparison.OrdinalIgnoreCase)))
        {
            return $@"{path}\shell";
        }

        return $@"HKEY_CLASSES_ROOT\{path}\shell";
    }

    private static ShellSubmenuEntry LoadEntry(string path, bool isSharedReference, string fallbackTitle)
    {
        string? title = RegistryEx.GetValue(path, "MUIVerb")?.ToString();
        if (string.IsNullOrWhiteSpace(title)) title = RegistryEx.GetValue(path, "")?.ToString();
        title = IndirectString.GetDirectString(title);
        if (string.IsNullOrWhiteSpace(title)) title = fallbackTitle;

        string commandPath = $@"{path}\command";
        string command = RegistryEx.GetValue(commandPath, "")?.ToString() ?? string.Empty;
        return new ShellSubmenuEntry(title, path, command, isSharedReference);
    }

    private static string ValidateCommandId(string? commandId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);
        string normalized = commandId.Trim();
        if (!IsSafeCommandId(normalized))
        {
            throw new ArgumentException("CommandStore references must be single registry key names.", nameof(commandId));
        }
        return normalized;
    }

    private static bool IsSafeCommandId(string commandId) =>
        commandId.Length > 0
        && commandId.IndexOfAny(new[] { '\\', '/', ';', '\0' }) < 0
        && commandId is not ("." or "..");

    private static string ValidateChildKeyName(string? keyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyName);
        string normalized = keyName.Trim();
        if (!IsSafeCommandId(normalized))
            throw new ArgumentException("Submenu child names must be single registry key names.", nameof(keyName));
        return normalized;
    }
}
