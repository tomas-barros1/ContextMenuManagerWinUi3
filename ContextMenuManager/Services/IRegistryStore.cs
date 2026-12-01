using Microsoft.Win32;

namespace ContextMenuManager.Services;

/// <summary>
/// Abstraction over registry operations so services and models can be unit-tested in memory.
/// </summary>
public interface IRegistryStore
{
    bool KeyExists(string regPath);
    void CreateKey(string regPath);
    string[] GetSubKeyNames(string regPath);
    object? GetValue(string regPath, string valueName);
    void SetValue(string regPath, string valueName, object value);
    void DeleteValue(string regPath, string valueName);
    void DeleteKeyTree(string regPath);
    void CopyTo(string srcPath, string dstPath);
    void MoveTo(string srcPath, string dstPath);
}

/// <summary>
/// Default <see cref="IRegistryStore"/> backed by the Windows Registry.
/// </summary>
public sealed class WindowsRegistryStore : IRegistryStore
{
    public bool KeyExists(string regPath)
    {
        using RegistryKey? key = RegistryEx.GetRegistryKey(regPath);
        return key != null;
    }

    public void CreateKey(string regPath)
    {
        using RegistryKey? key = RegistryEx.GetRegistryKey(regPath, writable: true, create: true);
    }

    public string[] GetSubKeyNames(string regPath)
    {
        using RegistryKey? key = RegistryEx.GetRegistryKey(regPath);
        return key?.GetSubKeyNames() ?? Array.Empty<string>();
    }

    public object? GetValue(string regPath, string valueName) =>
        Registry.GetValue(regPath, valueName, null);

    public void SetValue(string regPath, string valueName, object value) =>
        Registry.SetValue(regPath, valueName, value);

    public void DeleteValue(string regPath, string valueName)
    {
        using RegistryKey? key = RegistryEx.GetRegistryKey(regPath, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    public void DeleteKeyTree(string regPath)
    {
        string parentPath = RegistryEx.GetParentPath(regPath);
        string keyName = RegistryEx.GetKeyName(regPath);
        try
        {
            using RegistryKey? parent = RegistryEx.GetRegistryKey(parentPath, writable: true);
            parent?.DeleteSubKeyTree(keyName);
        }
        catch (ArgumentException)
        {
            // Subkey does not exist — nothing to delete.
        }
    }

    public void CopyTo(string srcPath, string dstPath)
    {
        using RegistryKey src = RegistryEx.GetRegistryKey(srcPath)
            ?? throw new InvalidOperationException($"Key not found: {srcPath}");
        using RegistryKey dst = RegistryEx.GetRegistryKey(dstPath, writable: true, create: true)
            ?? throw new InvalidOperationException($"Cannot create key: {dstPath}");

        foreach (string valueName in src.GetValueNames())
        {
            dst.SetValue(valueName,
                src.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) ?? string.Empty,
                src.GetValueKind(valueName));
        }

        foreach (string subKeyName in src.GetSubKeyNames())
        {
            CopyTo($"{srcPath}\\{subKeyName}", $"{dstPath}\\{subKeyName}");
        }
    }

    public void MoveTo(string srcPath, string dstPath)
    {
        CopyTo(srcPath, dstPath);
        DeleteKeyTree(srcPath);
    }
}
