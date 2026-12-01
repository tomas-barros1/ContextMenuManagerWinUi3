using System;
using System.Collections.Generic;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using ContextMenuManager.Tests.Helpers;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellItemLoaderTests : IDisposable
{
    private readonly IRegistryStore _previousStore;
    private readonly InMemoryRegistryStore _store = new();

    public ShellItemLoaderTests()
    {
        _previousStore = RegistryEx.Store;
        RegistryEx.Store = _store;
    }

    public void Dispose()
    {
        RegistryEx.Store = _previousStore;
    }

    [Fact]
    public void LoadScene_LoadsShellAndShellExEntriesFromStore()
    {
        Guid guid = Guid.Parse("11111111-2222-3333-4444-555555555555");
        _store.SetValue(@"HKEY_CLASSES_ROOT\*\shell\MyEditor", "MUIVerb", "Open in Editor");
        _store.SetValue(@"HKEY_CLASSES_ROOT\*\ShellEx\ContextMenuHandlers\MyExt", "", guid.ToString("B"));
        _store.SetValue(@"HKEY_CLASSES_ROOT\*\ShellEx\-ContextMenuHandlers\DisabledExt", "", guid.ToString("B"));

        List<ShellEntry> entries = ShellItemLoader.LoadScene(MenuScene.File);

        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, e => !e.IsShellEx && e.KeyName == "MyEditor" && e.Title == "Open in Editor");
        Assert.Contains(entries, e => e.IsShellEx && e.KeyName == "MyExt" && e.IsVisible && e.Guid == guid);
        Assert.Contains(entries, e => e.IsShellEx && e.KeyName == "DisabledExt" && !e.IsVisible && e.Guid == guid);
    }

    [Fact]
    public void CreateShellItem_CreatesUniqueKeysAndSetsValuesInStore()
    {
        string firstPath = ShellItemLoader.CreateShellItem(
            MenuScene.File, "First Item", "app.exe \"%1\"", "app.exe,0", isMulti: false);
        string secondPath = ShellItemLoader.CreateShellItem(
            MenuScene.File, "Second Multi", command: null, icon: null, isMulti: true);

        Assert.Equal(@"HKEY_CLASSES_ROOT\*\shell\Item", firstPath);
        Assert.Equal(@"HKEY_CLASSES_ROOT\*\shell\Item0", secondPath);
        Assert.Equal("First Item", _store.GetValue(firstPath, "MUIVerb"));
        Assert.Equal("app.exe \"%1\"", _store.GetValue($@"{firstPath}\command", ""));
        Assert.Equal("app.exe,0", _store.GetValue(firstPath, "Icon"));
        Assert.Equal(string.Empty, _store.GetValue(secondPath, "SubCommands"));
    }
}
