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

    public static IReadOnlyList<string> ParseCommandIds(string? value) =>
        (value ?? string.Empty)
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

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
}
