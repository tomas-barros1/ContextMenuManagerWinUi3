using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellSubmenuLoaderTests
{
    [Theory]
    [InlineData("Windows.copy;Windows.paste", 2)]
    [InlineData(" Windows.copy ; Windows.paste ;windows.copy ", 2)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void ParseCommandIdsTrimsRemovesEmptyAndDeduplicates(string? value, int expectedCount)
    {
        IReadOnlyList<string> actual = ShellSubmenuLoader.ParseCommandIds(value);

        Assert.Equal(expectedCount, actual.Count);
    }

    [Theory]
    [InlineData(@"Directory\Background\shell\Example", @"HKEY_CLASSES_ROOT\Directory\Background\shell\Example")]
    [InlineData(@"\Directory\shell\Example", @"HKEY_CLASSES_ROOT\Directory\shell\Example")]
    [InlineData(@"HKLM\Software\Example", @"HKLM\Software\Example")]
    [InlineData(@"HKEY_CURRENT_USER", @"HKEY_CURRENT_USER")]
    public void ResolveExtendedKeySupportsRelativeAndHiveQualifiedPaths(string path, string expected) =>
        Assert.Equal(expected, ShellSubmenuLoader.ResolveExtendedSubCommandsPath(path));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ResolveExtendedKeyRejectsEmptyPaths(string? path) =>
        Assert.ThrowsAny<ArgumentException>(() => ShellSubmenuLoader.ResolveExtendedSubCommandsPath(path!));
}
