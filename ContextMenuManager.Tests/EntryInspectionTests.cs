using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class EntryInspectionTests
{
    [Theory]
    [InlineData(@"HKCR\*\shell\Test", @"HKEY_CLASSES_ROOT\*\shell\Test")]
    [InlineData(@"hkcu\Software\Test", @"HKEY_CURRENT_USER\Software\Test")]
    [InlineData(@"HKLM\SOFTWARE", @"HKEY_LOCAL_MACHINE\SOFTWARE")]
    [InlineData(@"HKU\.DEFAULT", @"HKEY_USERS\.DEFAULT")]
    [InlineData("HKCC", "HKEY_CURRENT_CONFIG")]
    [InlineData(@"HKEY_CLASSES_ROOT\Folder\ShellEx\-ContextMenuHandlers\Test", @"HKEY_CLASSES_ROOT\Folder\ShellEx\-ContextMenuHandlers\Test")]
    public void RegistryPathsUseFullHiveNames(string input, string expected) =>
        Assert.Equal(expected, EntryInspection.NormalizeRegistryPath(input));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(@"INVALID\Software")]
    [InlineData(@"C:\file.reg")]
    [InlineData("HKCU\\Software\nTest")]
    [InlineData("HKCU\\Software\0Test")]
    public void InvalidRegistryPathsAreRejected(string input) =>
        Assert.ThrowsAny<ArgumentException>(() => EntryInspection.NormalizeRegistryPath(input));

    [Fact]
    public void MissingRegistryKeyFailsBeforeLaunchingRegedit()
    {
        string path = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
        Assert.Throws<IOException>(() => EntryInspection.OpenRegistry(path));
    }

    [Fact]
    public void ExplorerSelectsTheFileInsteadOfExecutingIt()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"InspectionTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "file with spaces, & Unicode 日本語.exe");
        try
        {
            File.WriteAllText(file, "This is a test file, not an executable.");
            var startInfo = EntryInspection.CreateExplorerStartInfo(file);
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), startInfo.FileName);
            Assert.Equal($"/select,\"{file}\"", startInfo.Arguments);
            Assert.False(startInfo.UseShellExecute);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MissingFileIsRejected() =>
        Assert.Throws<FileNotFoundException>(() => EntryInspection.CreateExplorerStartInfo(
            Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.dll")));

    [Fact]
    public void DirectoryIsNotTreatedAsAnExecutable() =>
        Assert.Throws<FileNotFoundException>(() => EntryInspection.CreateExplorerStartInfo(Path.GetTempPath()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingAssociatedPathIsRejected(string? path) =>
        Assert.ThrowsAny<ArgumentException>(() => EntryInspection.CreateExplorerStartInfo(path));
}
