using System;
using ContextMenuManager.Services;
using ContextMenuManager.Tests.Helpers;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class RegistryStoreTests : IDisposable
{
    private readonly IRegistryStore _previousStore;
    private readonly InMemoryRegistryStore _store = new();

    public RegistryStoreTests()
    {
        _previousStore = RegistryEx.Store;
        RegistryEx.Store = _store;
    }

    public void Dispose()
    {
        RegistryEx.Store = _previousStore;
    }

    [Fact]
    public void SetAndGetValue_UsesConfiguredStore()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\MyApp";

        RegistryEx.SetValue(path, "MUIVerb", "Open with MyApp");

        Assert.True(RegistryEx.KeyExists(path));
        Assert.Equal("Open with MyApp", RegistryEx.GetValue(path, "MUIVerb"));
    }

    [Fact]
    public void DeleteValue_RemovesOnlyTargetValue()
    {
        const string path = @"HKEY_CLASSES_ROOT\*\shell\MyApp";
        RegistryEx.SetValue(path, "MUIVerb", "MyApp");
        RegistryEx.SetValue(path, "Icon", "myapp.exe,0");

        RegistryEx.DeleteValue(path, "Icon");

        Assert.Equal("MyApp", RegistryEx.GetValue(path, "MUIVerb"));
        Assert.Null(RegistryEx.GetValue(path, "Icon"));
    }

    [Fact]
    public void MoveTo_CopiesSubkeysAndDeletesSource()
    {
        const string src = @"HKEY_CLASSES_ROOT\*\ShellEx\ContextMenuHandlers\MyExt";
        const string dst = @"HKEY_CLASSES_ROOT\*\ShellEx\-ContextMenuHandlers\MyExt";
        RegistryEx.SetValue(src, "", "{11111111-1111-1111-1111-111111111111}");
        RegistryEx.SetValue($@"{src}\Sub", "Flag", 1);

        RegistryEx.MoveTo(src, dst);

        Assert.False(RegistryEx.KeyExists(src));
        Assert.Equal("{11111111-1111-1111-1111-111111111111}", RegistryEx.GetValue(dst, ""));
        Assert.Equal(1, RegistryEx.GetValue($@"{dst}\Sub", "Flag"));
    }

    [Fact]
    public void GetSubKeyNames_ReturnsImmediateChildrenOnly()
    {
        const string root = @"HKEY_CLASSES_ROOT\*\shell";
        RegistryEx.CreateKey($@"{root}\Alpha\command");
        RegistryEx.CreateKey($@"{root}\Beta");

        string[] names = RegistryEx.GetSubKeyNames(root);

        Assert.Equal(new[] { "Alpha", "Beta" }, names);
    }

    [Fact]
    public void ParallelReadsAndWrites_DoNotCorruptStore()
    {
        System.Threading.Tasks.Parallel.For(0, 50, i =>
        {
            string path = $@"HKEY_CLASSES_ROOT\*\shell\Parallel{i}";
            _store.SetValue(path, "MUIVerb", $"App {i}");
            Assert.Equal($"App {i}", _store.GetValue(path, "MUIVerb"));
        });
    }
}
