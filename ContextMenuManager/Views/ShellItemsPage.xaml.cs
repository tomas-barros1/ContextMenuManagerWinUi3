using System.Collections.ObjectModel;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using ContextMenuManager.ViewModels;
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
    }

    private async Task LoadItemsAsync()
    {
        _loadCts?.Cancel();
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
                SoftwareBitmap? bmp = await Task.Run(() => ShellEntryIconLoader.LoadIcon(entry));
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
            if (RegistryEx.GetValue(item.RegPath, "SubCommands") != null)
            {
                await ShowSubCommandsManagerAsync(item);
                return;
            }
            if (!string.IsNullOrWhiteSpace(RegistryEx.GetValue(item.RegPath, "ExtendedSubCommandsKey")?.ToString()))
            {
                await ShowExtendedSubCommandsManagerAsync(item);
                return;
            }

            IReadOnlyList<ShellSubmenuEntry> children = ShellSubmenuLoader.Load(item.RegPath, item.IsShellEx);
            StackPanel content = new() { Spacing = 12 };
            if (children.Count == 0)
            {
                content.Children.Add(new TextBlock
                {
                    Text = Loc.Get("SubmenuEmpty"),
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            else
            {
                ListView list = new() { MaxHeight = 420, SelectionMode = ListViewSelectionMode.None };
                foreach (ShellSubmenuEntry child in children)
                {
                    StackPanel row = new() { Spacing = 3 };
                    row.Children.Add(new TextBlock { Text = child.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                    row.Children.Add(new TextBlock
                    {
                        Text = child.Command.Length > 0 ? child.Command : child.RegistryPath,
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                    });
                    list.Items.Add(row);
                }
                content.Children.Add(list);
            }

            ContentDialog dialog = new()
            {
                XamlRoot = XamlRoot,
                Title = Loc.Format("SubmenuTitle", item.Title),
                Content = content,
                CloseButtonText = Loc.Get("OK"),
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    private async Task ShowSubCommandsManagerAsync(ShellEntry item)
    {
        ComboBox commandPicker = new() { MinWidth = 320, PlaceholderText = Loc.Get("SubmenuChooseCommand") };
        Button addButton = new() { Content = Loc.Get("SubmenuAddReference"), IsEnabled = false };
        ListView referenceList = new() { MaxHeight = 320, SelectionMode = ListViewSelectionMode.None };
        TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
        StackPanel content = new() { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = Loc.Get("SubmenuReferenceDescription"), TextWrapping = TextWrapping.Wrap });
        content.Children.Add(commandPicker);
        content.Children.Add(addButton);
        content.Children.Add(referenceList);
        content.Children.Add(message);

        IReadOnlyList<ShellSubmenuEntry> catalog = ShellSubmenuLoader.LoadCommandStore();
        void Refresh()
        {
            IReadOnlyList<string> currentIds = ShellSubmenuLoader.ParseCommandIds(
                RegistryEx.GetValue(item.RegPath, "SubCommands")?.ToString());
            Dictionary<string, ShellSubmenuEntry> resolved = ShellSubmenuLoader.Load(item.RegPath, false)
                .Where(candidate => candidate.IsSharedReference)
                .ToDictionary(candidate => RegistryEx.GetKeyName(candidate.RegistryPath),
                    StringComparer.OrdinalIgnoreCase);
            referenceList.Items.Clear();
            foreach (string id in currentIds)
            {
                ShellSubmenuEntry entry = resolved.TryGetValue(id, out ShellSubmenuEntry? resolvedEntry)
                    && resolvedEntry != null
                    ? resolvedEntry
                    : new ShellSubmenuEntry(id, id, string.Empty, true);

                Grid row = new() { ColumnSpacing = 12 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                StackPanel details = new() { Spacing = 2 };
                details.Children.Add(new TextBlock { Text = entry.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                details.Children.Add(new TextBlock
                {
                    Text = entry.Command.Length > 0 ? entry.Command : id,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                });
                row.Children.Add(details);
                Button removeButton = new() { Content = Loc.Get("SubmenuRemoveReference") };
                Grid.SetColumn(removeButton, 1);
                row.Children.Add(removeButton);
                removeButton.Click += async (_, _) =>
                {
                    try
                    {
                        await ShellSubmenuLoader.UpdateSubCommandsReferencesAsync(item.RegPath,
                            currentIds.Where(current => !string.Equals(current, id, StringComparison.OrdinalIgnoreCase)));
                        message.Text = string.Empty;
                        Refresh();
                    }
                    catch (Exception ex)
                    {
                        message.Text = Loc.Format("OperationFailed", ex.Message);
                    }
                };
                referenceList.Items.Add(row);
            }

            commandPicker.ItemsSource = catalog
                .Where(entry => !currentIds.Contains(RegistryEx.GetKeyName(entry.RegistryPath), StringComparer.OrdinalIgnoreCase))
                .ToArray();
            addButton.IsEnabled = commandPicker.Items.Count > 0;
        }

        commandPicker.DisplayMemberPath = nameof(ShellSubmenuEntry.Title);
        commandPicker.SelectionChanged += (_, _) => addButton.IsEnabled = commandPicker.SelectedItem is ShellSubmenuEntry;
        addButton.Click += async (_, _) =>
        {
            if (commandPicker.SelectedItem is not ShellSubmenuEntry selected) return;
            try
            {
                string id = RegistryEx.GetKeyName(selected.RegistryPath);
                IReadOnlyList<string> current = ShellSubmenuLoader.ParseCommandIds(
                    RegistryEx.GetValue(item.RegPath, "SubCommands")?.ToString());
                await ShellSubmenuLoader.UpdateSubCommandsReferencesAsync(item.RegPath, current.Append(id));
                message.Text = string.Empty;
                Refresh();
            }
            catch (Exception ex)
            {
                message.Text = Loc.Format("OperationFailed", ex.Message);
            }
        };

        if (catalog.Count == 0) message.Text = Loc.Get("SubmenuCommandStoreEmpty");
        Refresh();
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Format("SubmenuTitle", item.Title),
            Content = content,
            CloseButtonText = Loc.Get("OK"),
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
    }

    private async Task ShowExtendedSubCommandsManagerAsync(ShellEntry item)
    {
        TextBox keyNameBox = new() { PlaceholderText = Loc.Get("SubmenuChildKeyName") };
        TextBox titleBox = new() { PlaceholderText = Loc.Get("SubmenuChildTitle") };
        TextBox commandBox = new() { PlaceholderText = Loc.Get("SubmenuChildCommand") };
        Button addButton = new() { Content = Loc.Get("SubmenuAddChild") };
        ListView childList = new() { MaxHeight = 340, SelectionMode = ListViewSelectionMode.None };
        TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
        StackPanel content = new() { Spacing = 10 };
        content.Children.Add(new TextBlock
        {
            Text = Loc.Get("SubmenuExtendedDescription"),
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(keyNameBox);
        content.Children.Add(titleBox);
        content.Children.Add(commandBox);
        content.Children.Add(addButton);
        content.Children.Add(childList);
        content.Children.Add(message);

        void Refresh()
        {
            childList.Items.Clear();
            foreach (ShellSubmenuEntry child in ShellSubmenuLoader.Load(item.RegPath, false)
                .Where(entry => !entry.IsSharedReference))
            {
                Grid row = new() { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                StackPanel editFields = new() { Spacing = 4 };
                editFields.Children.Add(new TextBlock
                {
                    Text = RegistryEx.GetKeyName(child.RegistryPath),
                    FontSize = 12,
                });
                TextBox childTitleBox = new() { Text = child.Title, PlaceholderText = Loc.Get("SubmenuChildTitle") };
                TextBox childCommandBox = new() { Text = child.Command, PlaceholderText = Loc.Get("SubmenuChildCommand") };
                editFields.Children.Add(childTitleBox);
                editFields.Children.Add(childCommandBox);
                row.Children.Add(editFields);
                StackPanel actions = new() { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
                Button saveButton = new() { Content = Loc.Get("SubmenuSaveChild") };
                Button removeButton = new() { Content = Loc.Get("SubmenuDeleteChild") };
                actions.Children.Add(saveButton);
                actions.Children.Add(removeButton);
                Grid.SetColumn(actions, 1);
                row.Children.Add(actions);
                saveButton.Click += async (_, _) =>
                {
                    try
                    {
                        await ShellSubmenuLoader.UpdateExtendedChildAsync(
                            item.RegPath, RegistryEx.GetKeyName(child.RegistryPath), childTitleBox.Text, childCommandBox.Text);
                        message.Text = string.Empty;
                        Refresh();
                    }
                    catch (Exception ex)
                    {
                        message.Text = Loc.Format("OperationFailed", ex.Message);
                    }
                };
                removeButton.Click += async (_, _) =>
                {
                    try
                    {
                        await ShellSubmenuLoader.DeleteExtendedChildAsync(item.RegPath, RegistryEx.GetKeyName(child.RegistryPath));
                        message.Text = string.Empty;
                        Refresh();
                    }
                    catch (Exception ex)
                    {
                        message.Text = Loc.Format("OperationFailed", ex.Message);
                    }
                };
                childList.Items.Add(row);
            }
        }

        addButton.Click += async (_, _) =>
        {
            try
            {
                await ShellSubmenuLoader.AddExtendedChildAsync(
                    item.RegPath, keyNameBox.Text, titleBox.Text, commandBox.Text);
                keyNameBox.Text = string.Empty;
                titleBox.Text = string.Empty;
                commandBox.Text = string.Empty;
                message.Text = string.Empty;
                Refresh();
            }
            catch (Exception ex)
            {
                message.Text = Loc.Format("OperationFailed", ex.Message);
            }
        };

        Refresh();
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Format("SubmenuTitle", item.Title),
            Content = content,
            CloseButtonText = Loc.Get("OK"),
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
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
        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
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
        TextBox txtText = new() { Header = Loc.Get("LabelDisplayText") };
        TextBox txtCommand = new() { Header = Loc.Get("InputCommandTitle") };
        TextBox txtIcon = new() { Header = Loc.Get("InputIconTitle"), PlaceholderText = Loc.Get("InputIconHint") };
        CheckBox chkMulti = new() { Content = Loc.Get("LabelMulti") };
        Button btnBrowse = new() { Content = Loc.Get("BrowseButton") };

        chkMulti.Checked += (s, _) => txtCommand.IsEnabled = false;
        chkMulti.Unchecked += (s, _) => txtCommand.IsEnabled = true;
        btnBrowse.Click += async (s, _) => await BrowseForCommandAsync(txtText, txtCommand);

        StackPanel panel = new()
        {
            Spacing = 12,
            MinWidth = 380,
            Children =
            {
                txtText,
                txtCommand,
                btnBrowse,
                txtIcon,
                chkMulti,
            },
        };

        ContentDialog dialog = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Get("DialogNewTitle"),
            Content = panel,
            PrimaryButtonText = Loc.Get("OK"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        txtText.TextChanged += (s, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(txtText.Text);

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        string text = txtText.Text.Trim();
        string? command = chkMulti.IsChecked == true ? null : txtCommand.Text?.Trim();
        string? icon = txtIcon.Text?.Trim();

        try
        {
            await Task.Run(() => ShellItemLoader.CreateShellItem(_scene, text, command, icon, chkMulti.IsChecked == true));
            SearchBox.Text = string.Empty;
            await LoadItemsAsync();
        }
        catch (Exception ex)
        {
            await ShowErrorAsync(Loc.Format("OperationFailed", ex.Message));
        }
    }

    /// <summary>Picks a file/program and builds the command, resolving the default handler for data files
    /// and appending %1/%V so the clicked object is passed to the entry (as in the original).</summary>
    private async Task BrowseForCommandAsync(TextBox txtText, TextBox txtCommand)
    {
        FileOpenPicker picker = new() { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker,
            WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file == null) return;

        if (string.IsNullOrWhiteSpace(txtText.Text))
        {
            txtText.Text = Path.GetFileNameWithoutExtension(file.Name);
        }

        string path = file.Path;
        string? exe = AssocQuery.GetExecutableForExtension(Path.GetExtension(path));
        string command = exe != null && File.Exists(exe)
            ? $"\"{exe}\" \"{path}\""
            : $"\"{path}\"";
        command += ShellItemLoader.GetArgumentSuffix(_scene);
        txtCommand.Text = command;
    }
}
