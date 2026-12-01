using System.Diagnostics;
using ContextMenuManager.Services;

namespace ContextMenuManager.Models;

/// <summary>
/// A shell context menu entry loaded from the registry.
/// Pure domain model (no UI framework dependencies); call <see cref="Initialize"/> or <see cref="Refresh"/>
/// to populate cached properties from <see cref="RegistryEx.Store"/>.
/// </summary>
public sealed class ShellEntry : ObservableObject
{
    public const string CommandStorePath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";
    private const string OpenInNewWindowPath = @"HKEY_CLASSES_ROOT\Folder\shell\opennewwindow";

    /// <summary>Localized string resolver; wired to <c>Loc.Get</c> by the app at startup.</summary>
    public static Func<string, string> Localize { get; set; } = static key => key;

    /// <summary>Special key names whose display names live in windows.storage.dll.</summary>
    private static readonly Dictionary<string, int> DefaultNameIndexes = new(StringComparer.OrdinalIgnoreCase)
    {
        { "open", 8496 }, { "edit", 8516 }, { "print", 8497 }, { "find", 8503 },
        { "play", 8498 }, { "runas", 8505 }, { "explore", 8502 }, { "preview", 8499 },
    };

    private static readonly Version Win10_1703 = new(10, 0, 15063);
    private static readonly Version Vista = new(6, 0);

    private static readonly string[] ClsidRoots =
    {
        @"HKEY_CLASSES_ROOT\CLSID",
        @"HKEY_CLASSES_ROOT\WOW6432Node\CLSID",
    };

    private bool _isVisible;
    private string _command = string.Empty;
    private string? _itemFilePath;
    private bool _hasSubItems;
    private string _title = string.Empty;
    private string _tooltip = string.Empty;
    private string? _iconLocation;
    private bool _hasShield;
    private string? _positionValue;
    private bool _onlyWithShift;
    private bool _onlyInExplorer;
    private bool _noWorkingDirectory;
    private bool _neverDefault;

    public ShellEntry(string regPath, bool isShellEx, Guid guid = default)
    {
        RegPath = regPath;
        IsShellEx = isShellEx;
        Guid = guid;
    }

    public string RegPath { get; private set; }
    public bool IsShellEx { get; }
    public Guid Guid { get; }
    public string KeyName => RegistryEx.GetKeyName(RegPath);
    public string CommandPath => $@"{RegPath}\command";

    public string? ItemFilePath => _itemFilePath;

    public bool IsOpenItem => KeyName.Equals("open", StringComparison.OrdinalIgnoreCase);

    public bool HasSubItems => _hasSubItems;

    /// <summary>Shell items can be edited; ShellEx (COM) handlers cannot.</summary>
    public bool CanEdit => !IsShellEx;

    public string Title => _title;

    /// <summary>
    /// Removes menu accelerator markers from display text: "&O" marks the keyboard
    /// shortcut letter shown underlined in Windows menus; "&&" is a literal ampersand.
    /// </summary>
    private static string StripMnemonics(string text) =>
        text.Replace("&&", "\u0000").Replace("&", "").Replace("\u0000", "&");

    public string Tooltip => _tooltip;

    private string ResolveTitle()
    {
        if (IsShellEx) return ResolveShellExTitle();

        // Menu name priority: MUIVerb > default value (single items only) > special key name > key name
        List<string> valueNames = new() { "MUIVerb" };
        if (!HasSubItems) valueNames.Add(string.Empty);

        foreach (string valueName in valueNames)
        {
            string? name = RegistryEx.GetValue(RegPath, valueName)?.ToString();
            name = IndirectString.GetDirectString(name);
            if (!string.IsNullOrEmpty(name)) return name;
        }

        if (DefaultNameIndexes.TryGetValue(KeyName.ToLowerInvariant(), out int index))
        {
            string name = IndirectString.GetDirectString($"@windows.storage.dll,-{index}");
            if (!string.IsNullOrEmpty(name)) return name;
        }

        return KeyName;
    }

    private string ResolveShellExTitle()
    {
        if (Guid != Guid.Empty)
        {
            foreach (string clsidRoot in ClsidRoots)
            {
                foreach (string valueName in new[] { "LocalizedString", "InfoTip", "" })
                {
                    string? text = RegistryEx.GetValue($@"{clsidRoot}\{Guid:B}", valueName)?.ToString();
                    text = IndirectString.GetDirectString(text);
                    if (!string.IsNullOrEmpty(text)) return text;
                }
            }

            string? filePath = GetGuidFilePath();
            if (File.Exists(filePath))
            {
                try
                {
                    string? description = FileVersionInfo.GetVersionInfo(filePath!).FileDescription;
                    if (!string.IsNullOrEmpty(description)) return description;
                }
                catch
                {
                    // fall through
                }
                return Path.GetFileName(filePath);
            }
        }

        string? defaultValue = RegistryEx.GetValue(RegPath, "")?.ToString();
        return KeyName.Equals($"{Guid:B}", StringComparison.OrdinalIgnoreCase)
            ? (string.IsNullOrEmpty(defaultValue) ? KeyName : defaultValue)
            : KeyName;
    }

    public string? GetClsidPath()
    {
        if (Guid == Guid.Empty) return null;
        foreach (string clsidRoot in ClsidRoots)
        {
            string path = $@"{clsidRoot}\{Guid:B}";
            if (RegistryEx.KeyExists(path)) return path;
        }
        return null;
    }

    public string? GetGuidFilePath()
    {
        if (Guid == Guid.Empty) return null;

        foreach (string clsidRoot in ClsidRoots)
        {
            foreach (string serverKey in new[] { "InprocServer32", "LocalServer32" })
            {
                string? codeBase = RegistryEx.GetValue($@"{clsidRoot}\{Guid:B}\{serverKey}", "CodeBase")?
                    .ToString()?.Replace("file:///", "").Replace('/', '\\');
                if (File.Exists(codeBase)) return codeBase!;

                string? serverPath = RegistryEx.GetValue($@"{clsidRoot}\{Guid:B}\{serverKey}", "")?.ToString();
                serverPath = ObjectPath.ExtractFilePath(serverPath);
                if (File.Exists(serverPath)) return serverPath;
            }
        }

        return null;
    }

    // ---- Visibility (port of ShellItem.ItemVisible / ShellExItem.ItemVisible) ----

    private static Version OsVersion => Environment.OSVersion.Version;

    private string ShellExPath => RegistryEx.GetParentPath(RegistryEx.GetParentPath(RegPath));
    private string ParentKeyName => RegistryEx.GetKeyName(RegistryEx.GetParentPath(RegPath));

    public bool IsVisible
    {
        get
        {
            if (IsShellEx)
            {
                return ParentKeyName.Equals("ContextMenuHandlers", StringComparison.OrdinalIgnoreCase);
            }

            if (OsVersion >= Win10_1703)
            {
                if (Convert.ToInt32(RegistryEx.GetValue(RegPath, "HideBasedOnVelocityId") ?? 0) == 0x639bc8) return false;
            }
            if (RegistryEx.GetValue(RegPath, "LegacyDisable") != null) return false;
            if (RegistryEx.GetValue(RegPath, "ProgrammaticAccessOnly") != null) return false;
            if (OsVersion > Vista && Convert.ToInt32(RegistryEx.GetValue(RegPath, "CommandFlags") ?? 0) % 16 >= 8) return false;
            return true;
        }
    }

    private void SetShellVisible(bool visible)
    {
        if (visible)
        {
            RegistryEx.DeleteValue(RegPath, "HideBasedOnVelocityId");
            RegistryEx.DeleteValue(RegPath, "LegacyDisable");
            RegistryEx.DeleteValue(RegPath, "ProgrammaticAccessOnly");
            if (OsVersion > Vista && Convert.ToInt32(RegistryEx.GetValue(RegPath, "CommandFlags") ?? 0) % 16 >= 8)
            {
                RegistryEx.DeleteValue(RegPath, "CommandFlags");
            }
        }
        else
        {
            if (OsVersion >= Win10_1703)
            {
                RegistryEx.SetValue(RegPath, "HideBasedOnVelocityId", 0x639bc8);
            }

            // LegacyDisable on Folder\shell\opennewwindow breaks taskbar Explorer and Win+E,
            // so only ProgrammaticAccessOnly is used there.
            if (!RegPath.StartsWith(OpenInNewWindowPath, StringComparison.OrdinalIgnoreCase))
            {
                RegistryEx.SetValue(RegPath, "LegacyDisable", string.Empty);
            }
            RegistryEx.SetValue(RegPath, "ProgrammaticAccessOnly", string.Empty);
        }
    }

    public async Task SetVisibleAsync(bool visible)
    {
        if (visible == IsVisible) return;
        if (!visible) EnsureCanRemove();

        if (IsShellEx)
        {
            RegPath = await ShellExVisibility.SetVisibleWithBackupAsync(
                RegPath, visible, RegistryBackup.DefaultDirectory);
        }
        else
        {
            await RegistryBackup.ExecuteAsync(new[] { RegPath }, RegistryBackup.DefaultDirectory,
                "visibility change", () => SetShellVisible(visible));
        }
        Refresh();
    }

    public Task EditWithBackupAsync(Action edit) => RegistryBackup.ExecuteAsync(
        new[] { RegPath }, RegistryBackup.DefaultDirectory, "edit", edit);

    public bool InitialVisible { get; private set; }

    public ShellEntry Initialize()
    {
        InitialVisible = IsVisible;
        _isVisible = InitialVisible;
        Refresh();
        return this;
    }

    public bool Visible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    // ---- Deletion ----

    private void EnsureCanRemove() => ShellEntryProtection.EnsureCanRemove(
        KeyName, IsShellEx, Guid, AppConfig.ProtectOpenItems, Localize("ProtectedEntryMessage"));

    public async Task DeleteAsync()
    {
        EnsureCanRemove();
        List<string> paths = new() { RegPath };
        if (IsShellEx)
        {
            // Back up both locations, if present, before deleting either one.
            string other = IsVisible
                ? $@"{ShellExPath}\-ContextMenuHandlers\{KeyName}"
                : $@"{ShellExPath}\ContextMenuHandlers\{KeyName}";
            if (RegistryEx.KeyExists(other)) paths.Add(other);
        }
        await RegistryBackup.DeleteAsync(paths, RegistryBackup.DefaultDirectory);
    }

    // ---- Editing (port of the original's context menu actions) ----

    /// <summary>Reloads cached metadata from the registry and notifies bindings.</summary>
    public void Refresh()
    {
        _command = RegistryEx.GetValue(CommandPath, "")?.ToString() ?? string.Empty;
        _itemFilePath = GetGuidFilePath() ?? ObjectPath.ExtractFilePath(_command);
        _hasSubItems = RegistryEx.GetValue(RegPath, "SubCommands") != null
            || !string.IsNullOrEmpty(RegistryEx.GetValue(RegPath, "ExtendedSubCommandsKey")?.ToString());
        _title = StripMnemonics(ResolveTitle());
        _tooltip = !string.IsNullOrEmpty(_itemFilePath) ? _itemFilePath
            : IsShellEx ? RegPath
            : !string.IsNullOrEmpty(_command) ? _command
            : RegPath;
        _iconLocation = RegistryEx.GetValue(RegPath, "Icon")?.ToString();
        _hasShield = RegistryEx.GetValue(RegPath, "HasLUAShield") != null;
        _positionValue = RegistryEx.GetValue(RegPath, "Position")?.ToString()?.ToLowerInvariant();
        _onlyWithShift = RegistryEx.GetValue(RegPath, "Extended") != null;
        _onlyInExplorer = RegistryEx.GetValue(RegPath, "OnlyInBrowserWindow") != null;
        _noWorkingDirectory = RegistryEx.GetValue(RegPath, "NoWorkingDirectory") != null;
        _neverDefault = RegistryEx.GetValue(RegPath, "NeverDefault") != null;

        RaisePropertyChanged(nameof(Title));
        RaisePropertyChanged(nameof(Tooltip));
        RaisePropertyChanged(nameof(HasSubItems));
        RaisePropertyChanged(nameof(CanEdit));
        RaisePropertyChanged(nameof(ItemFilePath));
        RaisePropertyChanged(nameof(ItemCommand));
        RaisePropertyChanged(nameof(IconLocation));
        RaisePropertyChanged(nameof(OnlyWithShift));
        RaisePropertyChanged(nameof(OnlyInExplorer));
        RaisePropertyChanged(nameof(NoWorkingDirectory));
        RaisePropertyChanged(nameof(NeverDefault));
        RaisePropertyChanged(nameof(HasShield));
        RaisePropertyChanged(nameof(IsPositionDefault));
        RaisePropertyChanged(nameof(IsPositionTop));
        RaisePropertyChanged(nameof(IsPositionBottom));
    }

    /// <summary>Renames the item by setting its MUIVerb value (MUIVerb wins over the default value).</summary>
    public void Rename(string? text)
    {
        // Windows hides menu items whose resolved name is 80+ characters long.
        if (!string.IsNullOrEmpty(text) && IndirectString.GetDirectString(text).Length >= 80)
        {
            throw new InvalidOperationException(Localize("ErrorTextTooLong"));
        }

        if (string.IsNullOrEmpty(text))
        {
            RegistryEx.DeleteValue(RegPath, "MUIVerb");
        }
        else
        {
            RegistryEx.SetValue(RegPath, "MUIVerb", text);
        }
        Refresh();
    }

    public string ItemCommand => _command;

    public void SetCommand(string command)
    {
        RegistryEx.SetValue(CommandPath, "", command);
        Refresh();
    }

    public string? IconLocation => _iconLocation;

    public void SetIcon(string location)
    {
        RegistryEx.SetValue(RegPath, "Icon", location);
        Refresh();
    }

    public void RemoveIcon()
    {
        RegistryEx.DeleteValue(RegPath, "Icon");
        RegistryEx.DeleteValue(RegPath, "HasLUAShield");
        Refresh();
    }

    public bool HasShield => _hasShield;

    public void SetShield(bool value)
    {
        if (value)
        {
            RegistryEx.SetValue(RegPath, "HasLUAShield", string.Empty);
        }
        else
        {
            RegistryEx.DeleteValue(RegPath, "HasLUAShield");
        }
        Refresh();
    }

    public bool IsPositionDefault => _positionValue is not ("top" or "bottom");
    public bool IsPositionTop => _positionValue == "top";
    public bool IsPositionBottom => _positionValue == "bottom";

    public void SetPosition(string? position)
    {
        if (position is "top" or "bottom")
        {
            RegistryEx.SetValue(RegPath, "Position", position);
        }
        else
        {
            RegistryEx.DeleteValue(RegPath, "Position");
        }
        Refresh();
    }

    public bool OnlyWithShift => _onlyWithShift;
    public bool OnlyInExplorer => _onlyInExplorer;
    public bool NoWorkingDirectory => _noWorkingDirectory;
    public bool NeverDefault => _neverDefault;

    private void SetFlagValue(string valueName, bool value)
    {
        if (value)
        {
            RegistryEx.SetValue(RegPath, valueName, string.Empty);
        }
        else
        {
            RegistryEx.DeleteValue(RegPath, valueName);
        }
        Refresh();
    }

    public void SetOnlyWithShift(bool value) => SetFlagValue("Extended", value);
    public void SetOnlyInExplorer(bool value) => SetFlagValue("OnlyInBrowserWindow", value);
    public void SetNoWorkingDirectory(bool value) => SetFlagValue("NoWorkingDirectory", value);
    public void SetNeverDefault(bool value) => SetFlagValue("NeverDefault", value);
}
