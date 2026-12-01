using System.Collections.ObjectModel;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using ContextMenuManager.ViewModels;
using ContextMenuManager.Views.Dialogs;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace ContextMenuManager.Views;

public sealed partial class ShellItemsPage : Page
{
    private MenuScene _scene;
    private readonly ShellItemsViewModel _viewModel = new();
    private readonly Dictionary<ShellEntry, ShellEntryItemViewModel> _itemVms = new();
    private readonly ObservableCollection<ShellEntryItemViewModel> _items = new();
    private CancellationTokenSource? _loadCts;
    private bool _suppressToggle;

    public ShellItemsPage()
    {
        InitializeComponent();
        ItemsList.ItemsSource = _items;
    }

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        _scene = (MenuScene)e.Parameter;
        await LoadItemsAsync();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
    }

    private async Task LoadItemsAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        CancellationTokenSource cts = new();
        _loadCts = cts;

        LoadingRing.IsActive = true;
        ItemsList.IsEnabled = false;

        try
        {
            await _viewModel.LoadAsync(_scene, cts.Token);
            if (cts.IsCancellationRequested) return;

            if (_viewModel.LastError != null)
            {
                await ShowErrorAsync(Loc.Format("OperationFailed", _viewModel.LastError));
                return;
            }

            _itemVms.Clear();
            foreach (ShellEntry entry in _viewModel.AllEntries)
            {
                _itemVms[entry] = new ShellEntryItemViewModel(entry);
            }

            SyncFilteredItems();
            ItemsList.IsEnabled = true;

            foreach (ShellEntry entry in _viewModel.AllEntries)
            {
                if (cts.IsCancellationRequested) return;
                using SoftwareBitmap? bmp = await Task.Run(() => ShellEntryIconLoader.LoadIcon(entry));
                if (cts.IsCancellationRequested) return;
                if (_itemVms.TryGetValue(entry, out var vm))
                {
                    await vm.SetBitmapAsync(bmp);
                }
            }
        }
        finally
        {
            if (!cts.IsCancellationRequested)
            {
                LoadingRing.IsActive = false;
                ItemsList.IsEnabled = true;
            }
        }
    }

    private void ApplyFilter()
    {
        _viewModel.ApplyFilter(SearchBox.Text);
        SyncFilteredItems();
    }

    private void SyncFilteredItems()
    {
        _items.Clear();
        foreach (ShellEntry entry in _viewModel.FilteredEntries)
        {
            if (_itemVms.TryGetValue(entry, out var vm))
            {
                _items.Add(vm);
            }
        }

        CountText.Text = _items.Count == 0
            ? Loc.Get("NoItems")
            : Loc.Format("ItemCount", _items.Count);
    }

    private void OnSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilter();

    private async void OnRefresh(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        await LoadItemsAsync();
    }

    private async void OnToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressToggle) return;
        if (sender is not CheckBox checkBox || checkBox.DataContext is not ShellEntryItemViewModel vm) return;
        ShellEntry item = vm.Entry;

        bool target = checkBox.IsChecked == true;
        ItemsList.IsEnabled = false;
        try
        {
            bool ok = await _viewModel.SetVisibleAsync(item, target);
            _suppressToggle = true;
            checkBox.IsChecked = item.IsVisible;
            _suppressToggle = false;
            if (!ok && _viewModel.LastError != null)
            {
                await ShowErrorAsync(Loc.Format("OperationFailed", _viewModel.LastError));
            }
        }
        finally
        {
            _suppressToggle = false;
            ItemsList.IsEnabled = true;
        }
    }

    private async void OnOpenRegistry(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        try
        {
            EntryInspection.OpenRegistry(item.RegPath);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnShowFile(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        try
        {
            string? filePath = item.ItemFilePath;
            if (string.IsNullOrWhiteSpace(filePath))
                throw new FileNotFoundException(Loc.Get("AssociatedFileUnavailable"));
            EntryInspection.ShowFile(filePath);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnFileProperties(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        try
        {
            string? filePath = item.ItemFilePath;
            if (string.IsNullOrWhiteSpace(filePath))
                throw new FileNotFoundException(Loc.Get("AssociatedFileUnavailable"));
            FileProperties.Show(filePath, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnWebSearch(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        try
        {
            EntryWebSearch.Open(item.Title, item.IsShellEx ? item.Guid : Guid.Empty);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnOpenSubmenu(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;

        try
        {
            await SubmenuDialogs.ShowSubmenuAsync(XamlRoot, item);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnExportRegistry(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;

        try
        {
            FileSavePicker picker = new()
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = "ContextMenuManager-backup",
            };
            picker.FileTypeChoices.Add("Registry (*.reg)", new List<string> { ".reg" });
            WinRT.Interop.InitializeWithWindow.Initialize(picker,
                WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            StorageFile? file = await picker.PickSaveFileAsync();
            if (file == null) return;

            await RegistryExport.ExportAsync(item.RegPath, file.Path);
            ContentDialog dialog = new()
            {
                XamlRoot = XamlRoot,
                Title = Loc.Get("ExportRegistrySuccessTitle"),
                Content = file.Path,
                CloseButtonText = Loc.Get("OK"),
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ShellEntryItemViewModel vm }) return;
        ShellEntry item = vm.Entry;

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Get("DeleteConfirmTitle"),
            Content = Loc.Format("DeleteConfirmMessage", item.Title)
                + "\n\n" + Loc.Get("DeleteBackupNotice"),
            PrimaryButtonText = Loc.Get("Delete"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        ItemsList.IsEnabled = false;
        try
        {
            if (await _viewModel.DeleteAsync(item))
            {
                _itemVms.Remove(item);
                _items.Remove(vm);
                CountText.Text = _items.Count == 0
                    ? Loc.Get("NoItems")
                    : Loc.Format("ItemCount", _items.Count);
            }
            else if (_viewModel.LastError != null)
            {
                await ShowErrorAsync(Loc.Format("OperationFailed", _viewModel.LastError));
            }
        }
        finally
        {
            ItemsList.IsEnabled = true;
        }
    }

    private async Task ShowErrorAsync(string message)
    {
        XamlRoot? root = XamlRoot ?? App.MainWindow?.Content?.XamlRoot;
        if (root == null) return;

        ContentDialog dialog = new()
        {
            XamlRoot = root,
            Title = Loc.Get("ErrorTitle"),
            Content = message,
            CloseButtonText = Loc.Get("Cancel"),
        };
        await dialog.ShowAsync();
    }

    // ---- Editing ----

    private static ShellEntry? GetItem(object sender) =>
        (sender as FrameworkElement)?.DataContext switch
        {
            ShellEntryItemViewModel vm => vm.Entry,
            ShellEntry entry => entry,
            _ => null,
        };

    /// <summary>Asks for confirmation when editing the 'open' verb, which Windows relies on.</summary>
    private async Task<bool> ConfirmOpenItemAsync(ShellEntry item)
    {
        if (!AppConfig.ProtectOpenItems || !item.IsOpenItem) return true;

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Get("WarningOpenItemTitle"),
            Content = Loc.Get("WarningOpenItem"),
            PrimaryButtonText = Loc.Get("Yes"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task<string?> ShowInputDialogAsync(string title, string initialText, string? hint = null)
    {
        TextBox input = new()
        {
            Text = initialText,
            Header = hint,
        };

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = input,
            PrimaryButtonText = Loc.Get("OK"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? input.Text : null;
    }

    private async Task RunEditAsync(ShellEntry item, Action action, bool refreshIcon = false)
    {
        ItemsList.IsEnabled = false;
        try
        {
            if (await _viewModel.EditAsync(item, action))
            {
                if (refreshIcon) await RefreshItemIconAsync(item);
            }
            else if (_viewModel.LastError != null)
            {
                await ShowErrorAsync(Loc.Format("OperationFailed", _viewModel.LastError));
            }
        }
        finally
        {
            ItemsList.IsEnabled = true;
        }
    }

    private async Task RefreshItemIconAsync(ShellEntry item)
    {
        if (!_itemVms.TryGetValue(item, out var vm)) return;
        SoftwareBitmap? bmp = await Task.Run(() => ShellEntryIconLoader.LoadIcon(item));
        await vm.SetBitmapAsync(bmp);
    }

    private async void OnRename(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;

        string? text = await ShowInputDialogAsync(Loc.Get("InputRenameTitle"), item.Title);
        if (text == null) return;
        if (!await ConfirmOpenItemAsync(item)) return;
        await RunEditAsync(item, () => item.Rename(text));
    }

    private async void OnChangeCommand(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;

        string? command = await ShowInputDialogAsync(Loc.Get("InputCommandTitle"), item.ItemCommand);
        if (command == null) return;
        if (!await ConfirmOpenItemAsync(item)) return;
        await RunEditAsync(item, () => item.SetCommand(command), refreshIcon: true);
    }

    private async void OnChangeIcon(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;

        string? location = await ShowInputDialogAsync(
            Loc.Get("InputIconTitle"), item.IconLocation ?? string.Empty, Loc.Get("InputIconHint"));
        if (location == null) return;
        if (!await ConfirmOpenItemAsync(item)) return;
        await RunEditAsync(item, () => item.SetIcon(location), refreshIcon: true);
    }

    private async void OnRemoveIcon(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        if (!await ConfirmOpenItemAsync(item)) return;
        await RunEditAsync(item, item.RemoveIcon, refreshIcon: true);
    }

    private async void OnToggleShield(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item
            || sender is not ToggleMenuFlyoutItem toggle) return;
        await RunEditAsync(item, () => item.SetShield(toggle.IsChecked), refreshIcon: true);
    }

    private async void OnSetPositionDefault(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        await RunEditAsync(item, () => item.SetPosition(null));
    }

    private async void OnSetPositionTop(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        await RunEditAsync(item, () => item.SetPosition("top"));
    }

    private async void OnSetPositionBottom(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item) return;
        await RunEditAsync(item, () => item.SetPosition("bottom"));
    }

    private async void OnToggleOnlyShift(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item
            || sender is not ToggleMenuFlyoutItem toggle) return;
        await RunEditAsync(item, () => item.SetOnlyWithShift(toggle.IsChecked));
    }

    private async void OnToggleOnlyExplorer(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item
            || sender is not ToggleMenuFlyoutItem toggle) return;
        await RunEditAsync(item, () => item.SetOnlyInExplorer(toggle.IsChecked));
    }

    private async void OnToggleNoWorkDir(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item
            || sender is not ToggleMenuFlyoutItem toggle) return;
        await RunEditAsync(item, () => item.SetNoWorkingDirectory(toggle.IsChecked));
    }

    private async void OnToggleNeverDefault(object sender, RoutedEventArgs e)
    {
        if (GetItem(sender) is not { } item
            || sender is not ToggleMenuFlyoutItem toggle) return;
        await RunEditAsync(item, () => item.SetNeverDefault(toggle.IsChecked));
    }

    // ---- New item (port of NewShellDialog) ----

    private async void OnNew(object sender, RoutedEventArgs e)
    {
        try
        {
            if (await NewShellItemDialog.ShowAsync(XamlRoot, _scene))
            {
                SearchBox.Text = string.Empty;
                await LoadItemsAsync();
            }
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }
}
