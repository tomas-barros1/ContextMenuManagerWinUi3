using ContextMenuManager.Models;
using ContextMenuManager.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ContextMenuManager.Views.Dialogs;

/// <summary>
/// Dialogs for viewing and editing submenu entries (<c>SubCommands</c> and <c>ExtendedSubCommandsKey</c>).
/// </summary>
internal static class SubmenuDialogs
{
    public static async Task ShowSubmenuAsync(XamlRoot xamlRoot, ShellEntry item)
    {
        if (RegistryEx.GetValue(item.RegPath, "SubCommands") != null)
        {
            await ShowSubCommandsManagerAsync(xamlRoot, item);
            return;
        }
        if (!string.IsNullOrWhiteSpace(RegistryEx.GetValue(item.RegPath, "ExtendedSubCommandsKey")?.ToString()))
        {
            await ShowExtendedSubCommandsManagerAsync(xamlRoot, item);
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
            XamlRoot = xamlRoot,
            Title = Loc.Format("SubmenuTitle", item.Title),
            Content = content,
            CloseButtonText = Loc.Get("OK"),
        };
        await dialog.ShowAsync();
    }

    private static async Task ShowSubCommandsManagerAsync(XamlRoot xamlRoot, ShellEntry item)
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
            XamlRoot = xamlRoot,
            Title = Loc.Format("SubmenuTitle", item.Title),
            Content = content,
            CloseButtonText = Loc.Get("OK"),
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
    }

    private static async Task ShowExtendedSubCommandsManagerAsync(XamlRoot xamlRoot, ShellEntry item)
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
            XamlRoot = xamlRoot,
            Title = Loc.Format("SubmenuTitle", item.Title),
            Content = content,
            CloseButtonText = Loc.Get("OK"),
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
    }
}
