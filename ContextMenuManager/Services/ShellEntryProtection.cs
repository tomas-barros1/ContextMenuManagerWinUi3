namespace ContextMenuManager.Services;

/// <summary>Safety policy for operations that can break opening files or shortcuts.</summary>
public static class ShellEntryProtection
{
    public static readonly Guid ShortcutOpenHandler = new("00021401-0000-0000-c000-000000000046");

    // Missing or malformed settings must not silently disable protection.
    public static bool IsEnabled(string? setting) =>
        !bool.TryParse(setting, out bool enabled) || enabled;

    public static bool IsEssential(string keyName, bool isShellEx, Guid guid) =>
        isShellEx
            ? guid == ShortcutOpenHandler
            : keyName.Equals("open", StringComparison.OrdinalIgnoreCase);

    public static void EnsureCanRemove(string keyName, bool isShellEx, Guid guid, bool enabled, string message)
    {
        if (enabled && IsEssential(keyName, isShellEx, guid))
            throw new InvalidOperationException(message);
    }
}
