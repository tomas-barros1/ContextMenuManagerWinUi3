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

    [Fact]
    public async Task ExtendedChildAddEditAndDeleteBackUpEachAffectedTree()
    {
        string root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
        string parentPath = $@"{root}\Parent";
        string containerPath = $@"{root}\Children";
        string childPath = $@"{containerPath}\OpenWith";
        string backupDirectory = Path.Combine(Path.GetTempPath(), $"ExtendedSubmenu-{Guid.NewGuid():N}");
        try
        {
            using (RegistryEx.GetRegistryKey(parentPath, writable: true, create: true)!) { }
            using (RegistryEx.GetRegistryKey(containerPath, writable: true, create: true)!) { }
            RegistryEx.SetValue(parentPath, "ExtendedSubCommandsKey", containerPath);

            await ShellSubmenuLoader.AddExtendedChildAsync(
                parentPath, "OpenWith", "Open with test", "test.exe %1", backupDirectory);
            Assert.Equal("Open with test", RegistryEx.GetValue(childPath, "MUIVerb"));
            Assert.Equal("test.exe %1", RegistryEx.GetValue($@"{childPath}\command", ""));

            await ShellSubmenuLoader.UpdateExtendedChildAsync(
                parentPath, "OpenWith", "Updated title", "updated.exe %1", backupDirectory);
            Assert.Equal("Updated title", RegistryEx.GetValue(childPath, "MUIVerb"));
            Assert.Equal("updated.exe %1", RegistryEx.GetValue($@"{childPath}\command", ""));

            await ShellSubmenuLoader.DeleteExtendedChildAsync(parentPath, "OpenWith", backupDirectory);
            Assert.Null(RegistryEx.GetRegistryKey(childPath));
            Assert.Equal(3, Directory.GetFiles(backupDirectory, "entry-1.reg", SearchOption.AllDirectories).Length);
        }
        finally
        {
            RegistryEx.DeleteKeyTree(root);
            if (Directory.Exists(backupDirectory)) Directory.Delete(backupDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task FailedExtendedChildBackupLeavesExistingValuesUnchanged()
    {
        string root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
        string parentPath = $@"{root}\Parent";
        string containerPath = $@"{root}\Children";
        string childPath = $@"{containerPath}\OpenWith";
        string blocker = Path.Combine(Path.GetTempPath(), $"ExtendedSubmenuBlock-{Guid.NewGuid():N}");
        try
        {
            using (RegistryEx.GetRegistryKey(parentPath, writable: true, create: true)!) { }
            using (RegistryEx.GetRegistryKey($@"{childPath}\command", writable: true, create: true)!) { }
            RegistryEx.SetValue(parentPath, "ExtendedSubCommandsKey", containerPath);
            RegistryEx.SetValue(childPath, "MUIVerb", "Original title");
            RegistryEx.SetValue($@"{childPath}\command", "", "original.exe");
            await File.WriteAllTextAsync(blocker, "not a directory");

            await Assert.ThrowsAnyAsync<IOException>(() => ShellSubmenuLoader.UpdateExtendedChildAsync(
                parentPath, "OpenWith", "Changed title", "changed.exe", blocker));

            Assert.Equal("Original title", RegistryEx.GetValue(childPath, "MUIVerb"));
            Assert.Equal("original.exe", RegistryEx.GetValue($@"{childPath}\command", ""));
        }
        finally
        {
            RegistryEx.DeleteKeyTree(root);
            if (File.Exists(blocker)) File.Delete(blocker);
        }
    }
}
