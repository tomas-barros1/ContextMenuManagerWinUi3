using ContextMenuManager.Services;
using Microsoft.Win32;
using Xunit;

namespace ContextMenuManager.Tests;

// No real shell registrations are touched; each test owns a unique HKCU subtree.
public sealed class ShellExVisibilityTests : IDisposable
{
    private readonly string _root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
    private string Active => $@"{_root}\ShellEx\ContextMenuHandlers\TestHandler";
    private string Disabled => $@"{_root}\ShellEx\-ContextMenuHandlers\TestHandler";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangesStateAndPreservesRegistryData(bool visible)
    {
        string source = visible ? Disabled : Active;
        string target = visible ? Active : Disabled;
        Seed(source);

        Assert.Equal(target, ShellExVisibility.SetVisible(source, visible));
        using var oldKey = RegistryEx.GetRegistryKey(source);
        Assert.Null(oldKey);
        AssertData(target);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SettingCurrentStateIsANoOp(bool visible)
    {
        string path = visible ? Active : Disabled;
        Seed(path);

        Assert.Equal(path, ShellExVisibility.SetVisible(path, visible));
        AssertData(path);
        using var otherKey = RegistryEx.GetRegistryKey(visible ? Disabled : Active);
        Assert.Null(otherKey);
    }

    [Fact]
    public void DisableThenEnableRestoresOriginalLocation()
    {
        Seed(Active);
        string path = ShellExVisibility.SetVisible(Active, false);
        Assert.Equal(Disabled, path);
        path = ShellExVisibility.SetVisible(path, true);
        Assert.Equal(Active, path);
        AssertData(path);
        using var disabledKey = RegistryEx.GetRegistryKey(Disabled);
        Assert.Null(disabledKey);
    }

    private static void Seed(string path)
    {
        RegistryEx.SetValue(path, "", "{00000000-0000-0000-0000-000000000001}");
        RegistryEx.SetValue(path, "Number", 42);
        using var child = RegistryEx.GetRegistryKey($@"{path}\Child", writable: true, create: true)!;
        child.SetValue("Expandable", @"%TEMP%\test", RegistryValueKind.ExpandString);
    }

    private static void AssertData(string path)
    {
        // Reopen keys to check persistence, not in-memory state.
        using var key = RegistryEx.GetRegistryKey(path);
        Assert.NotNull(key);
        Assert.Equal("{00000000-0000-0000-0000-000000000001}", key.GetValue(""));
        Assert.Equal(42, key.GetValue("Number"));
        Assert.Equal(RegistryValueKind.DWord, key.GetValueKind("Number"));
        using var child = key.OpenSubKey("Child");
        Assert.NotNull(child);
        Assert.Equal(RegistryValueKind.ExpandString, child.GetValueKind("Expandable"));
        Assert.Equal(@"%TEMP%\test", child.GetValue("Expandable", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
    }

    public void Dispose() => RegistryEx.DeleteKeyTree(_root);
}
