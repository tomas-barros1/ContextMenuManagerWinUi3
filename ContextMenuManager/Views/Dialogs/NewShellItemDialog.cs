using Windows.Storage;
using Windows.Storage.Pickers;
using ContextMenuManager.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ContextMenuManager.Views.Dialogs;

/// <summary>
/// Dialog for creating a new shell context menu entry (port of <c>NewShellDialog</c>).
/// </summary>
internal static class NewShellItemDialog
{
    public static async Task<bool> ShowAsync(XamlRoot xamlRoot, MenuScene scene)
    {
        TextBox txtText = new() { Header = Loc.Get("LabelDisplayText") };
        TextBox txtCommand = new() { Header = Loc.Get("InputCommandTitle") };
        TextBox txtIcon = new() { Header = Loc.Get("InputIconTitle"), PlaceholderText = Loc.Get("InputIconHint") };
        CheckBox chkMulti = new() { Content = Loc.Get("LabelMulti") };
        Button btnBrowse = new() { Content = Loc.Get("BrowseButton") };

        chkMulti.Checked += (_, _) => txtCommand.IsEnabled = false;
        chkMulti.Unchecked += (_, _) => txtCommand.IsEnabled = true;
        btnBrowse.Click += async (_, _) => await BrowseForCommandAsync(scene, txtText, txtCommand);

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
            XamlRoot = xamlRoot,
            Title = Loc.Get("DialogNewTitle"),
            Content = panel,
            PrimaryButtonText = Loc.Get("OK"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        txtText.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(txtText.Text);

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return false;

        string text = txtText.Text.Trim();
        string? command = chkMulti.IsChecked == true ? null : txtCommand.Text?.Trim();
        string? icon = txtIcon.Text?.Trim();

        await Task.Run(() => ShellItemLoader.CreateShellItem(scene, text, command, icon, chkMulti.IsChecked == true));
        return true;
    }

    private static async Task BrowseForCommandAsync(MenuScene scene, TextBox txtText, TextBox txtCommand)
    {
        if (App.MainWindow == null) return;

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
        txtCommand.Text = command + ShellItemLoader.GetArgumentSuffix(scene);
    }
}
