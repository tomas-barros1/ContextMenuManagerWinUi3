using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellEntryProtectionTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("invalid", true)]
    [InlineData("true", true)]
    [InlineData("False", false)]
    public void SettingsDefaultToSafeState(string? setting, bool expected) =>
        Assert.Equal(expected, ShellEntryProtection.IsEnabled(setting));

    [Theory]
    [InlineData("open", false, false, true)]
    [InlineData("OPEN", false, false, true)]
    [InlineData("opennewwindow", false, false, false)]
    [InlineData("print", false, false, false)]
    [InlineData("Shortcut", true, true, true)]
    [InlineData("open", true, false, false)]
    [InlineData("Other", true, false, false)]
    [InlineData("Other", false, true, false)]
    public void OnlyEssentialEntriesAreBlocked(string name, bool shellEx, bool shortcutGuid, bool blocked)
    {
        Guid guid = shortcutGuid ? ShellEntryProtection.ShortcutOpenHandler : Guid.Empty;
        const string message = "Localized protection message";
        void Remove() => ShellEntryProtection.EnsureCanRemove(name, shellEx, guid, true, message);

        Assert.Equal(blocked, ShellEntryProtection.IsEssential(name, shellEx, guid));
        if (blocked)
            Assert.Equal(message, Assert.Throws<InvalidOperationException>(Remove).Message);
        else
            Remove();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitOptOutAllowsEssentialEntries(bool shellEx)
    {
        ShellEntryProtection.EnsureCanRemove("open", shellEx,
            ShellEntryProtection.ShortcutOpenHandler, false, "Blocked");
    }
}
