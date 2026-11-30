using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class ShellSubmenuLoaderTests
{
    [Theory]
    [InlineData("Windows.copy;Windows.paste", 2)]
    [InlineData(" Windows.copy ; Windows.paste ;windows.copy ", 2)]
    [InlineData("Windows.copy;../escape", 1)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void ParseCommandIdsTrimsRemovesEmptyAndDeduplicates(string? value, int expectedCount)
    {
        IReadOnlyList<string> actual = ShellSubmenuLoader.ParseCommandIds(value);

        Assert.Equal(expectedCount, actual.Count);
    }

    [Fact]
    public void SerializeCommandIdsUsesSemicolonsAndRemovesDuplicates() =>
        Assert.Equal("Windows.copy;Windows.paste", ShellSubmenuLoader.SerializeCommandIds(
            new[] { "Windows.copy", "Windows.paste", "windows.COPY" }));

    [Theory]
    [InlineData(@"Windows\copy")]
    [InlineData("Windows/copy")]
    [InlineData("Windows.copy;Windows.paste")]
    [InlineData("..")]
    public void SerializeCommandIdsRejectsPathSeparatorsAndMultipleIds(string id) =>
        Assert.Throws<ArgumentException>(() => ShellSubmenuLoader.SerializeCommandIds(new[] { id }));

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

    [Fact]
    public async Task FailedBackupLeavesSubCommandsReferencesUnchanged()
    {
        string registryPath = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
        string blocker = Path.Combine(Path.GetTempPath(), $"SubmenuBackup-{Guid.NewGuid():N}");
        try
        {
            using (RegistryEx.GetRegistryKey(registryPath, writable: true, create: true)!) { }
            RegistryEx.SetValue(registryPath, "SubCommands", "Windows.original");
            await File.WriteAllTextAsync(blocker, "not a directory");

            await Assert.ThrowsAnyAsync<IOException>(() => ShellSubmenuLoader.UpdateSubCommandsReferencesAsync(
                registryPath, new[] { "Windows.replacement" }, blocker));

            Assert.Equal("Windows.original", RegistryEx.GetValue(registryPath, "SubCommands"));
        }
        finally
        {
            RegistryEx.DeleteKeyTree(registryPath);
            if (File.Exists(blocker)) File.Delete(blocker);
        }
    }
}
