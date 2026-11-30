using ContextMenuManager.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ContextMenuManager.Views;

public sealed partial class SettingsPage : Page
{
    private bool _initializing = true;

    private sealed record LanguageOption(string Tag, string Label)
    {
        public override string ToString() => Label;
    }

    public SettingsPage()
    {
        InitializeComponent();
        VersionText.Text = Loc.Format("VersionFormat",
            (typeof(App).Assembly.GetName().Version ?? new Version(1, 0)).ToString());
        LoadLanguages();
        ProtectOpenToggle.IsOn = AppConfig.ProtectOpenItems;
        _initializing = false;
    }

    private void LoadLanguages()
    {
        string? current = AppConfig.Get(App.LanguageOverrideKey);

        List<LanguageOption> languages = new()
        {
            new(string.Empty, Loc.Get("LanguageSystem")),
            new("en-US", "English"),
            new("pt-BR", "Português (Brasil)"),
        };

        LanguageCombo.ItemsSource = languages;
        LanguageCombo.SelectedItem = languages.FirstOrDefault(l => l.Tag == current) ?? languages[0];
    }

    private void OnProtectionChanged(object sender, RoutedEventArgs e)
    {
        if (!_initializing) AppConfig.ProtectOpenItems = ProtectOpenToggle.IsOn;
    }

    private async void OnOpenBackupFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(RegistryBackup.DefaultDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = RegistryBackup.DefaultDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ContentDialog dialog = new()
            {
                XamlRoot = XamlRoot,
                Title = Loc.Get("ErrorTitle"),
                Content = Loc.Format("OperationFailed", ex.Message),
                CloseButtonText = Loc.Get("OK"),
            };
            await dialog.ShowAsync();
        }
    }

    private async void OnRestartExplorer(object sender, RoutedEventArgs e)
    {
        ContentDialog confirmation = new()
        {
            XamlRoot = XamlRoot,
            Title = Loc.Get("RestartExplorerTitle"),
            Content = Loc.Get("RestartExplorerConfirmation"),
            PrimaryButtonText = Loc.Get("RestartExplorerButton.Content"),
            CloseButtonText = Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };

        if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            ExplorerRestarter.Restart();
        }
        catch (Exception ex)
        {
            ContentDialog error = new()
            {
                XamlRoot = XamlRoot,
                Title = Loc.Get("ErrorTitle"),
                Content = Loc.Format("OperationFailed", ex.Message),
                CloseButtonText = Loc.Get("OK"),
            };
            await error.ShowAsync();
        }
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || LanguageCombo.SelectedItem is not LanguageOption option) return;

        // Apply on the next launch. In particular, the empty System default tag
        // must never be passed to MRT's PrimaryLanguageOverride setter.
        AppConfig.Set(App.LanguageOverrideKey, string.IsNullOrEmpty(option.Tag) ? null : option.Tag);

        RestartNote.Visibility = Visibility.Visible;
    }
}
