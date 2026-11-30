using Xunit;

namespace ContextMenuManager.Tests;

// Source contracts supplement (but do not replace) the WinUI navigation smoke test.
public sealed class SettingsInitializationTests
{
    private static string Source(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void InitialLanguageSelectionIsGuardedBeforeSaving()
    {
        string page = Source("SettingsPage.txt");
        Assert.Contains("private bool _initializing = true;", page);
        Assert.True(page.IndexOf("LoadLanguages();", StringComparison.Ordinal)
            < page.IndexOf("_initializing = false;", StringComparison.Ordinal));
        string handler = page[page.IndexOf("private void OnLanguageChanged(", StringComparison.Ordinal)..];
        Assert.Contains("if (_initializing || LanguageCombo.SelectedItem is not LanguageOption option) return;", handler);
        Assert.True(handler.IndexOf("if (_initializing", StringComparison.Ordinal)
            < handler.IndexOf("AppConfig.Set(", StringComparison.Ordinal));
    }

    [Fact]
    public void LanguageChangesAreSavedForRestartWithoutCallingMrt()
    {
        string page = Source("SettingsPage.txt");
        Assert.DoesNotContain("ApplicationLanguages.PrimaryLanguageOverride =", page);
        Assert.Contains("AppConfig.Set(App.LanguageOverrideKey, string.IsNullOrEmpty(option.Tag) ? null : option.Tag);", page);
        Assert.Contains("RestartNote.Visibility = Visibility.Visible;", page);
    }

    [Fact]
    public void StartupOnlyAppliesNonEmptyLanguageOverride()
    {
        string app = Source("App.txt");
        Assert.Contains("if (!string.IsNullOrEmpty(lang))", app);
        Assert.Contains("ApplicationLanguages.PrimaryLanguageOverride = lang;", app);
        Assert.True(app.IndexOf("if (!string.IsNullOrEmpty(lang))", StringComparison.Ordinal)
            < app.IndexOf("ApplicationLanguages.PrimaryLanguageOverride = lang;", StringComparison.Ordinal));
    }
}
