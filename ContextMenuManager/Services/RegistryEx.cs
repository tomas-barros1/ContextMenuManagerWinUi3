using Microsoft.Win32;

namespace ContextMenuManager.Services;

/// <summary>
/// Registry helpers accepting full registry paths such as "HKEY_CLASSES_ROOT\...\shell\open".
/// Port of BluePointLilac.Methods.RegistryEx.
/// </summary>
public static class RegistryEx
{
    private static readonly IRegistryStore DefaultStore = new WindowsRegistryStore();
    private static readonly AsyncLocal<IRegistryStore?> StoreOverride = new();

    public static IRegistryStore Store
    {
        get => StoreOverride.Value ?? DefaultStore;
        set => StoreOverride.Value = ReferenceEquals(value, DefaultStore) ? null : value;
    }

    private static void GetRootAndSubPath(string regPath, out RegistryKey root, out string subPath)
    {
        string rootName;
        int index = regPath.IndexOf('\\');
        if (index > 0)
        {
            rootName = regPath[..index].ToUpperInvariant();
            subPath = regPath[(index + 1)..];
        }
        else
        {
            rootName = regPath;
            subPath = string.Empty;
        }

        root = rootName switch
        {
            "HKEY_CLASSES_ROOT" or "HKCR" => Registry.ClassesRoot,
            "HKEY_CURRENT_USER" or "HKCU" => Registry.CurrentUser,
            "HKEY_LOCAL_MACHINE" or "HKLM" => Registry.LocalMachine,
            "HKEY_USERS" or "HKU" => Registry.Users,
            "HKEY_CURRENT_CONFIG" or "HKCC" => Registry.CurrentConfig,
            _ => throw new ArgumentException($"Unknown registry root: {regPath}", nameof(regPath)),
        };
    }

    public static string GetParentPath(string regPath) => regPath[..regPath.LastIndexOf('\\')];

    public static string GetKeyName(string regPath) => regPath[(regPath.LastIndexOf('\\') + 1)..];

    public static RegistryKey? GetRegistryKey(string regPath, bool writable = false, bool create = false)
    {
        GetRootAndSubPath(regPath, out RegistryKey root, out string subPath);
        using (root)
        {
            return create
                ? root.CreateSubKey(subPath, writable)
                : root.OpenSubKey(subPath, writable);
        }
    }

    public static bool KeyExists(string regPath) => Store.KeyExists(regPath);

    public static void CreateKey(string regPath) => Store.CreateKey(regPath);

    public static string[] GetSubKeyNames(string regPath) => Store.GetSubKeyNames(regPath);

    public static object? GetValue(string regPath, string valueName) => Store.GetValue(regPath, valueName);

    public static void SetValue(string regPath, string valueName, object value) =>
        Store.SetValue(regPath, valueName, value);

    public static void DeleteValue(string regPath, string valueName) =>
        Store.DeleteValue(regPath, valueName);

    public static void DeleteKeyTree(string regPath) =>
        Store.DeleteKeyTree(regPath);

    public static void CopyTo(string srcPath, string dstPath) =>
        Store.CopyTo(srcPath, dstPath);

    public static void MoveTo(string srcPath, string dstPath) =>
        Store.MoveTo(srcPath, dstPath);
}
