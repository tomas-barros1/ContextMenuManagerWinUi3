using Windows.Graphics.Imaging;
using ContextMenuManager.Models;

namespace ContextMenuManager.Services;

/// <summary>
/// Loads WinUI <see cref="SoftwareBitmap"/> icons for a <see cref="ShellEntry"/>.
/// Kept separate from <see cref="ShellEntry"/> so the domain model stays UI-independent.
/// </summary>
public static class ShellEntryIconLoader
{
    public static SoftwareBitmap? LoadIcon(ShellEntry entry) =>
        entry.IsShellEx ? LoadShellExIcon(entry) : LoadShellIcon(entry);

    private static SoftwareBitmap? LoadShellIcon(ShellEntry entry)
    {
        string? iconLocation = RegistryEx.GetValue(entry.RegPath, "Icon")?.ToString();
        if (!string.IsNullOrEmpty(iconLocation))
        {
            SoftwareBitmap? bmp = ShellIcons.GetIconFromLocation(iconLocation);
            if (bmp != null) return bmp;
            string? path = iconLocation.Split(',')[0];
            if (Path.GetExtension(path)?.ToLowerInvariant() == ".exe")
            {
                return ShellIcons.GetIconFromFile("imageres.dll", -15);
            }
        }

        if (RegistryEx.GetValue(entry.RegPath, "HasLUAShield") != null)
        {
            return ShellIcons.GetIconFromFile("imageres.dll", -78);
        }

        string? filePath = entry.ItemFilePath;
        if (!string.IsNullOrEmpty(filePath))
        {
            return ShellIcons.GetFileIcon(filePath)
                ?? (Path.HasExtension(filePath) ? ShellIcons.GetExtensionIcon(Path.GetExtension(filePath)) : null)
                ?? ShellIcons.GetIconFromFile("imageres.dll", -2);
        }

        return ShellIcons.GetIconFromFile("imageres.dll", -2);
    }

    private static SoftwareBitmap? LoadShellExIcon(ShellEntry entry)
    {
        if (entry.Guid == Guid.Empty) return ShellIcons.GetIconFromFile("imageres.dll", -2);

        string? clsidPath = entry.GetClsidPath();
        if (clsidPath != null)
        {
            string? iconLocation = RegistryEx.GetValue(clsidPath, "DefaultIcon")?.ToString();
            SoftwareBitmap? bmp = ShellIcons.GetIconFromLocation(iconLocation);
            if (bmp != null) return bmp;
        }

        string? filePath = entry.GetGuidFilePath();
        if (!string.IsNullOrEmpty(filePath))
        {
            return ShellIcons.GetFileIcon(filePath)
                ?? ShellIcons.GetIconFromFile("imageres.dll", -2);
        }

        return ShellIcons.GetIconFromFile("imageres.dll", -2);
    }
}
