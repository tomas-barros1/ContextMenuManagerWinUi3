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

    public static string ResolveExtendedSubCommandsPath(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string path = value.Trim().TrimStart('\\');
        if (RegistryHives.Any(hive => path.Equals(hive, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(hive + "\\", StringComparison.OrdinalIgnoreCase)))
        {
            return path;
        }

        return $@"HKEY_CLASSES_ROOT\{path}";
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
}
