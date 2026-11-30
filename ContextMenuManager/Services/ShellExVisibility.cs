namespace ContextMenuManager.Services;

/// <summary>Moves a handler between active and disabled registry locations.</summary>
public static class ShellExVisibility
{
    public static string SetVisible(string regPath, bool visible)
    {
        string shellExPath = RegistryEx.GetParentPath(RegistryEx.GetParentPath(regPath));
        string keyName = RegistryEx.GetKeyName(regPath);
        string destination = visible
            ? $@"{shellExPath}\ContextMenuHandlers\{keyName}"
            : $@"{shellExPath}\-ContextMenuHandlers\{keyName}";

        if (destination.Equals(regPath, StringComparison.OrdinalIgnoreCase)) return regPath;

        RegistryEx.MoveTo(regPath, destination);
        return destination;
    }
}
