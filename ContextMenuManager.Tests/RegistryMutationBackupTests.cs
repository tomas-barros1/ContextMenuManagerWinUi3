using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class RegistryMutationBackupTests : IDisposable
{
    private readonly string _root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"MutationBackupTests-{Guid.NewGuid():N}");
    private string Active => $@"{_root}\ShellEx\ContextMenuHandlers\Handler";
    private string Disabled => $@"{_root}\ShellEx\-ContextMenuHandlers\Handler";

    public RegistryMutationBackupTests() => Directory.CreateDirectory(_directory);

    [Theory]
    [InlineData("MUIVerb")]
    [InlineData("Icon")]
    [InlineData("Position")]
    [InlineData("Extended")]
    public async Task EditsPreserveOriginalValueBeforeMutation(string valueName)
    {
        RegistryEx.SetValue(_root, valueName, "original");
        string? exported = null;
        string snapshot = await RegistryBackup.ExecuteAsync(new[] { _root }, _directory, "edit", () =>
        {
            // Assert inside the mutation: export must already exist at this point.
            string directory = Assert.Single(Directory.GetDirectories(_directory));
            exported = File.ReadAllText(Path.Combine(directory, "entry-1.reg"));
            RegistryEx.SetValue(_root, valueName, "modified");
        });

        Assert.Contains($"\"{valueName}\"=\"original\"", exported!);
        Assert.Equal("modified", RegistryEx.GetValue(_root, valueName));
        Assert.Contains("before edit", await File.ReadAllTextAsync(Path.Combine(snapshot, "README.txt")));
    }

    [Fact]
    public async Task BackupFailureNeverInvokesMutation()
    {
        RegistryEx.SetValue(_root, "", "original");
        bool invoked = false;
        await Assert.ThrowsAsync<IOException>(() => RegistryBackup.ExecuteAsync(
            new[] { _root, $@"{_root}\Missing" }, _directory, "edit", () => invoked = true));
        Assert.False(invoked);
        Assert.Equal("original", RegistryEx.GetValue(_root, ""));
    }

    [Fact]
    public async Task MutationFailureRetainsBackup()
    {
        RegistryEx.SetValue(_root, "", "original");
        await Assert.ThrowsAsync<InvalidOperationException>(() => RegistryBackup.ExecuteAsync(
            new[] { _root }, _directory, "edit", () => throw new InvalidOperationException("Mutation failed")));
        string snapshot = Assert.Single(Directory.GetDirectories(_directory));
        Assert.Contains("original", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-1.reg")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VisibilityChangeBacksUpSourceAndExistingDestination(bool visible)
    {
        string source = visible ? Disabled : Active;
        string destination = visible ? Active : Disabled;
        RegistryEx.SetValue(source, "", "source original");
        RegistryEx.SetValue(destination, "", "destination original");

        string result = await ShellExVisibility.SetVisibleWithBackupAsync(source, visible, _directory);

        Assert.Equal(destination, result);
        string snapshot = Assert.Single(Directory.GetDirectories(_directory));
        Assert.Contains("source original", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-1.reg")));
        Assert.Contains("destination original", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-2.reg")));
        Assert.Equal("source original", RegistryEx.GetValue(destination, ""));
        using var oldKey = RegistryEx.GetRegistryKey(source);
        Assert.Null(oldKey);
    }

    [Fact]
    public async Task VisibilityChangeWithAbsentDestinationOnlyExportsSource()
    {
        RegistryEx.SetValue(Active, "", "original");
        Assert.Equal(Disabled, await ShellExVisibility.SetVisibleWithBackupAsync(Active, false, _directory));
        string snapshot = Assert.Single(Directory.GetDirectories(_directory));
        Assert.Single(Directory.GetFiles(snapshot, "*.reg"));
        Assert.Equal("original", RegistryEx.GetValue(Disabled, ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnchangedVisibilityDoesNotCreateBackup(bool visible)
    {
        string path = visible ? Active : Disabled;
        RegistryEx.SetValue(path, "", "original");
        Assert.Equal(path, await ShellExVisibility.SetVisibleWithBackupAsync(path, visible, _directory));
        Assert.Empty(Directory.GetDirectories(_directory));
        Assert.Equal("original", RegistryEx.GetValue(path, ""));
    }

    [Fact]
    public async Task VisibilityBackupFailureLeavesBothLocationsUnchanged()
    {
        RegistryEx.SetValue(Active, "", "active original");
        RegistryEx.SetValue(Disabled, "", "disabled original");
        string blocked = Path.Combine(_directory, "file");
        await File.WriteAllTextAsync(blocked, "not a directory");

        await Assert.ThrowsAnyAsync<IOException>(() =>
            ShellExVisibility.SetVisibleWithBackupAsync(Active, false, blocked));

        Assert.Equal("active original", RegistryEx.GetValue(Active, ""));
        Assert.Equal("disabled original", RegistryEx.GetValue(Disabled, ""));
    }

    public void Dispose()
    {
        RegistryEx.DeleteKeyTree(_root);
        Directory.Delete(_directory, recursive: true);
    }
}
