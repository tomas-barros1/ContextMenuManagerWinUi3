using System.Diagnostics;

namespace ContextMenuManager.Services;

/// <summary>Opens Windows inspection tools without executing an entry's command.</summary>
public static class EntryInspection
{
    private const string RegeditSettings = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";

    public static string NormalizeRegistryPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path.Contains('\0') || path.Contains('\r') || path.Contains('\n'))
            throw new ArgumentException("Invalid registry path.", nameof(path));

        int separator = path.IndexOf('\\');
        string root = separator < 0 ? path : path[..separator];
        string suffix = separator < 0 ? string.Empty : path[separator..];
        string fullRoot = root.ToUpperInvariant() switch
        {
            "HKCR" or "HKEY_CLASSES_ROOT" => "HKEY_CLASSES_ROOT",
            "HKCU" or "HKEY_CURRENT_USER" => "HKEY_CURRENT_USER",
            "HKLM" or "HKEY_LOCAL_MACHINE" => "HKEY_LOCAL_MACHINE",
            "HKU" or "HKEY_USERS" => "HKEY_USERS",
            "HKCC" or "HKEY_CURRENT_CONFIG" => "HKEY_CURRENT_CONFIG",
            _ => throw new ArgumentException("Unsupported registry root.", nameof(path)),
        };
        return fullRoot + suffix;
    }

    public static void OpenRegistry(string registryPath)
    {
        string path = NormalizeRegistryPath(registryPath);
        using var key = RegistryEx.GetRegistryKey(path);
        if (key == null) throw new IOException($"Registry key no longer exists: {path}");

        // Regedit reads LastKey at startup. A separate instance avoids depending on
        // the selection/state of an already running Registry Editor window.
        RegistryEx.SetValue(RegeditSettings, "LastKey", path);
        ProcessStartInfo startInfo = new()
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe"),
            UseShellExecute = true,
        };
        startInfo.ArgumentList.Add("/m");
        using var process = Process.Start(startInfo);
    }

    internal static string RequireExistingFile(string? filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath)) throw new FileNotFoundException("The associated file could not be found.", fullPath);
        return fullPath;
    }

    public static ProcessStartInfo CreateExplorerStartInfo(string? filePath)
    {
        string fullPath = RequireExistingFile(filePath);
        return new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            // File.Exists rejects invalid Windows filenames, including quote characters.
            Arguments = $"/select,\"{fullPath}\"",
            UseShellExecute = false,
        };
    }

    public static void ShowFile(string? filePath)
    {
        using var process = Process.Start(CreateExplorerStartInfo(filePath));
    }
}
