using ContextMenuManager.Models;
using ContextMenuManager.Services;

namespace ContextMenuManager.ViewModels;

/// <summary>
/// Pure C# ViewModel managing loading, filtering, visibility toggling, editing, and deletion
/// of <see cref="ShellEntry"/> items for a <see cref="MenuScene"/>.
/// </summary>
public sealed class ShellItemsViewModel : ObservableObject
{
    private readonly Func<MenuScene, List<ShellEntry>> _loader;
    private readonly Func<ShellEntry, Action, Task> _editExecutor;
    private readonly Func<ShellEntry, bool, Task> _visibilityExecutor;
    private readonly Func<ShellEntry, Task> _deleteExecutor;
    private readonly List<ShellEntry> _allEntries = new();
    private readonly List<ShellEntry> _filteredEntries = new();

    private bool _isLoading;
    private bool _isBusy;
    private string? _lastError;
    private string _searchQuery = string.Empty;

    public ShellItemsViewModel() : this(ShellItemLoader.LoadScene)
    {
    }

    public ShellItemsViewModel(
        Func<MenuScene, List<ShellEntry>> loader,
        Func<ShellEntry, Action, Task>? editExecutor = null,
        Func<ShellEntry, bool, Task>? visibilityExecutor = null,
        Func<ShellEntry, Task>? deleteExecutor = null)
    {
        _loader = loader;
        _editExecutor = editExecutor ?? (static (entry, edit) => entry.EditWithBackupAsync(edit));
        _visibilityExecutor = visibilityExecutor ?? (static (entry, target) => entry.SetVisibleAsync(target));
        _deleteExecutor = deleteExecutor ?? (static entry => entry.DeleteAsync());
    }

    public IReadOnlyList<ShellEntry> AllEntries => _allEntries;
    public IReadOnlyList<ShellEntry> FilteredEntries => _filteredEntries;

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string? LastError
    {
        get => _lastError;
        private set => SetProperty(ref _lastError, value);
    }

    public string SearchQuery => _searchQuery;

    public async Task LoadAsync(MenuScene scene, CancellationToken ct = default)
    {
        IsLoading = true;
        LastError = null;
        try
        {
            List<ShellEntry> loaded = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                return _loader(scene);
            }, ct);

            if (ct.IsCancellationRequested) return;

            _allEntries.Clear();
            _allEntries.AddRange(loaded);
            ApplyFilter(_searchQuery);
        }
        catch (OperationCanceledException)
        {
            // Navigation or refresh superseded this load.
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ApplyFilter(string? query)
    {
        _searchQuery = query?.Trim() ?? string.Empty;
        _filteredEntries.Clear();

        foreach (ShellEntry entry in _allEntries)
        {
            if (_searchQuery.Length == 0
                || entry.Title.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)
                || entry.KeyName.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase))
            {
                _filteredEntries.Add(entry);
            }
        }

        RaisePropertyChanged(nameof(FilteredEntries));
    }

    public async Task<bool> SetVisibleAsync(ShellEntry entry, bool target)
    {
        IsBusy = true;
        LastError = null;
        try
        {
            await _visibilityExecutor(entry, target);
            entry.Visible = entry.IsVisible;
            return true;
        }
        catch (Exception ex)
        {
            entry.Visible = entry.IsVisible;
            LastError = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> DeleteAsync(ShellEntry entry)
    {
        IsBusy = true;
        LastError = null;
        try
        {
            await _deleteExecutor(entry);
            _allEntries.Remove(entry);
            _filteredEntries.Remove(entry);
            RaisePropertyChanged(nameof(FilteredEntries));
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> EditAsync(ShellEntry entry, Action edit)
    {
        IsBusy = true;
        LastError = null;
        try
        {
            await _editExecutor(entry, edit);
            return true;
        }
        catch (Exception ex)
        {
            entry.Refresh();
            LastError = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
