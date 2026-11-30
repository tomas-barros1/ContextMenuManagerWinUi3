namespace ContextMenuManager.Services;

/// <summary>Moves a handler between active and disabled registry locations.</summary>
public static class ShellExVisibility
{
    public static async Task<string> SetVisibleWithBackupAsync(string regPath, bool visible, string backupDirectory)
    {
        string destination = GetDestination(regPath, visible);
        if (destination.Equals(regPath, StringComparison.OrdinalIgnoreCase)) return regPath;

        List<string> paths = new() { regPath };
        using (var existingDestination = RegistryEx.GetRegistryKey(destination))
        {
            if (existingDestination != null) paths.Add(destination);
        }

        await RegistryBackup.ExecuteAsync(paths, backupDirectory, "visibility change",
            () => SetVisible(regPath, visible));
        return destination;
    }

    private static string GetDestination(string regPath, bool visible)
    {
        string shellExPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(regPath));
        string keyName = RegistryEx.GetKeyName(regPath);
        return visible
            ? $@"{shellExPath}\ContextMenuHandlers\{keyName}"
            : $@"{shellExPath}\-ContextMenuHandlers\{keyName}";
    }

    public static string SetVisible(string regPath, bool visible)
    {
        string destination = GetDestination(regPath, visible);
        if (destination.Equals(regPath, StringComparison.OrdinalIgnoreCase)) return regPath;

        RegistryEx.MoveTo(regPath, destination);
        return destination;
    }
}
