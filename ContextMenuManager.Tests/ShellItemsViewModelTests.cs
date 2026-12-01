using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using ContextMenuManager.Tests.Helpers;
using ContextMenuManager.ViewModels;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellItemsViewModelTests : IDisposable
{
    private readonly IRegistryStore _previousStore;
    private readonly InMemoryRegistryStore _store = new();

    public ShellItemsViewModelTests()
    {
        _previousStore = RegistryEx.Store;
        RegistryEx.Store = _store;
    }

    public void Dispose()
    {
        RegistryEx.Store = _previousStore;
    }

    private ShellEntry CreateEntry(string keyName, string title)
    {
        string path = $@"HKEY_CLASSES_ROOT\*\shell\{keyName}";
        _store.SetValue(path, "MUIVerb", title);
        return new ShellEntry(path, isShellEx: false).Initialize();
    }

    [Fact]
    public async Task LoadAsync_PopulatesEntriesAndClearsIsLoading()
    {
        var entries = new List<ShellEntry>
        {
            CreateEntry("AppOne", "First App"),
            CreateEntry("AppTwo", "Second App"),
        };
        var vm = new ShellItemsViewModel(_ => entries);

        await vm.LoadAsync(MenuScene.File);

        Assert.False(vm.IsLoading);
        Assert.Null(vm.LastError);
        Assert.Equal(2, vm.AllEntries.Count);
        Assert.Equal(2, vm.FilteredEntries.Count);
    }

    [Fact]
    public async Task LoadAsync_CapturesExceptionInLastErrorInsteadOfCrashing()
    {
        var vm = new ShellItemsViewModel(_ => throw new InvalidOperationException("Registry unavailable"));

        await vm.LoadAsync(MenuScene.File);

        Assert.False(vm.IsLoading);
        Assert.Equal("Registry unavailable", vm.LastError);
        Assert.Empty(vm.AllEntries);
    }

    [Fact]
    public async Task LoadAsync_IgnoresCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var vm = new ShellItemsViewModel(_ => throw new OperationCanceledException(cts.Token));

        await vm.LoadAsync(MenuScene.File, cts.Token);

        Assert.False(vm.IsLoading);
        Assert.Null(vm.LastError);
    }

    [Fact]
    public async Task ApplyFilter_MatchesTitleOrKeyNameCaseInsensitively()
    {
        var entries = new List<ShellEntry>
        {
            CreateEntry("NotepadKey", "Edit with Editor"),
            CreateEntry("OtherKey", "Something Else"),
        };
        var vm = new ShellItemsViewModel(_ => entries);
        await vm.LoadAsync(MenuScene.File);

        vm.ApplyFilter("notepad");
        Assert.Single(vm.FilteredEntries);
        Assert.Equal("NotepadKey", vm.FilteredEntries[0].KeyName);

        vm.ApplyFilter("ELSE");
        Assert.Single(vm.FilteredEntries);
        Assert.Equal("OtherKey", vm.FilteredEntries[0].KeyName);

        vm.ApplyFilter("  ");
        Assert.Equal(2, vm.FilteredEntries.Count);
    }

    [Fact]
    public async Task EditAsync_RefreshesEntryAndSetsLastErrorWhenActionThrows()
    {
        ShellEntry entry = CreateEntry("EditMe", "Original");
        var vm = new ShellItemsViewModel(
            _ => new List<ShellEntry> { entry },
            (_, action) => { action(); return Task.CompletedTask; });
        await vm.LoadAsync(MenuScene.File);

        bool ok = await vm.EditAsync(entry, () => throw new InvalidOperationException("Bad edit"));

        Assert.False(ok);
        Assert.Equal("Bad edit", vm.LastError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task SetVisibleAsync_RestoresVisibleAndSetsLastErrorOnFailure()
    {
        ShellEntry entry = CreateEntry("ToggleFail", "Toggle Fail");
        var vm = new ShellItemsViewModel(
            _ => new List<ShellEntry> { entry },
            visibilityExecutor: (_, _) => throw new UnauthorizedAccessException("Access denied"));
        await vm.LoadAsync(MenuScene.File);

        entry.Visible = false;
        bool ok = await vm.SetVisibleAsync(entry, false);

        Assert.False(ok);
        Assert.True(entry.Visible);
        Assert.Equal("Access denied", vm.LastError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task DeleteAsync_RemovesEntryFromAllAndFilteredOnSuccess()
    {
        ShellEntry entry = CreateEntry("DeleteMe", "Delete Me");
        var vm = new ShellItemsViewModel(
            _ => new List<ShellEntry> { entry },
            deleteExecutor: _ => Task.CompletedTask);
        await vm.LoadAsync(MenuScene.File);

        bool ok = await vm.DeleteAsync(entry);

        Assert.True(ok);
        Assert.Empty(vm.AllEntries);
        Assert.Empty(vm.FilteredEntries);
        Assert.Null(vm.LastError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task DeleteAsync_KeepsEntryAndSetsLastErrorOnFailure()
    {
        ShellEntry entry = CreateEntry("Protected", "Protected");
        var vm = new ShellItemsViewModel(
            _ => new List<ShellEntry> { entry },
            deleteExecutor: _ => throw new InvalidOperationException("Protected entry"));
        await vm.LoadAsync(MenuScene.File);

        bool ok = await vm.DeleteAsync(entry);

        Assert.False(ok);
        Assert.Single(vm.AllEntries);
        Assert.Single(vm.FilteredEntries);
        Assert.Equal("Protected entry", vm.LastError);
        Assert.False(vm.IsBusy);
    }
}
