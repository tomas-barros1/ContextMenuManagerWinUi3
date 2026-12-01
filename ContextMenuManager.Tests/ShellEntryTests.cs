using System;
using System.Threading.Tasks;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using ContextMenuManager.Tests.Helpers;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellEntryTests : IDisposable
{
    private readonly IRegistryStore _previousStore;
    private readonly InMemoryRegistryStore _store = new();

    public ShellEntryTests()
    {
        _previousStore = RegistryEx.Store;
        RegistryEx.Store = _store;
    }

    public void Dispose()
    {
        RegistryEx.Store = _previousStore;
    }

    [Fact]
    public void Initialize_ResolvesTitleAndStripsMnemonics()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\MyApp";
        _store.SetValue(path, "MUIVerb", "&Open with && Edit");

        ShellEntry entry = new ShellEntry(path, isShellEx: false).Initialize();

        Assert.Equal("Open with & Edit", entry.Title);
    }

    [Fact]
    public void Initialize_CachesPropertiesWithoutReReadingRegistryOnEveryAccess()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\CachedApp";
        _store.SetValue(path, "MUIVerb", "Initial Title");
        _store.SetValue(path, "Extended", string.Empty);
        _store.SetValue(path, "Position", "top");

        ShellEntry entry = new ShellEntry(path, isShellEx: false).Initialize();

        // Mutate store directly without calling Refresh()
        _store.SetValue(path, "MUIVerb", "Changed In Registry");
        _store.DeleteValue(path, "Extended");
        _store.SetValue(path, "Position", "bottom");

        Assert.Equal("Initial Title", entry.Title);
        Assert.True(entry.OnlyWithShift);
        Assert.True(entry.IsPositionTop);

        entry.Refresh();

        Assert.Equal("Changed In Registry", entry.Title);
        Assert.False(entry.OnlyWithShift);
        Assert.True(entry.IsPositionBottom);
    }

    [Fact]
    public void Initialize_DetectsSubItemsAndCanEdit()
    {
        const string shellPath = @"HKEY_CLASSES_ROOT\*\shell\Multi";
        _store.SetValue(shellPath, "SubCommands", "item1;item2");

        ShellEntry shellEntry = new ShellEntry(shellPath, isShellEx: false).Initialize();
        ShellEntry shellExEntry = new ShellEntry(@"HKEY_CLASSES_ROOT\*\ShellEx\ContextMenuHandlers\Ext", isShellEx: true, Guid.NewGuid()).Initialize();

        Assert.True(shellEntry.HasSubItems);
        Assert.True(shellEntry.CanEdit);
        Assert.False(shellExEntry.CanEdit);
    }

    [Fact]
    public void Rename_ThrowsWhenTitleReaches80Characters()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\LongApp";
        _store.SetValue(path, "MUIVerb", "Short");
        ShellEntry entry = new ShellEntry(path, isShellEx: false).Initialize();

        string tooLong = new('a', 80);
        Assert.Throws<InvalidOperationException>(() => entry.Rename(tooLong));
    }

    [Fact]
    public void Rename_UpdatesCachedTitle()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\RenameApp";
        _store.SetValue(path, "MUIVerb", "Old");
        ShellEntry entry = new ShellEntry(path, isShellEx: false).Initialize();

        entry.Rename("New Name");

        Assert.Equal("New Name", entry.Title);
        Assert.Equal("New Name", _store.GetValue(path, "MUIVerb"));
    }

    [Fact]
    public void IsVisible_ReflectsShellExFolderState()
    {
        Guid guid = Guid.NewGuid();
        var visible = new ShellEntry($@"HKEY_CLASSES_ROOT\*\ShellEx\ContextMenuHandlers\MyExt", isShellEx: true, guid).Initialize();
        var hidden = new ShellEntry($@"HKEY_CLASSES_ROOT\*\ShellEx\-ContextMenuHandlers\MyExt", isShellEx: true, guid).Initialize();

        Assert.True(visible.IsVisible);
        Assert.False(hidden.IsVisible);
    }
}
