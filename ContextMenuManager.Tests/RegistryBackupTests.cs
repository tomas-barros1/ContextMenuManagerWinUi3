using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class RegistryBackupTests : IDisposable
{
    private readonly string _root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"RegistryBackupTests-{Guid.NewGuid():N}");
    private string Active => $@"{_root}\ShellEx\ContextMenuHandlers\Handler";
    private string Disabled => $@"{_root}\ShellEx\-ContextMenuHandlers\Handler";

    public RegistryBackupTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public async Task ExportsAllLocationsBeforeDeletingThem()
    {
        RegistryEx.SetValue(Active, "", "active payload");
        RegistryEx.SetValue(Disabled, "", "disabled payload");
        RegistryEx.SetValue($@"{Active}\Child", "Value", 42);

        string snapshot = await RegistryBackup.DeleteAsync(new[] { Active, Disabled }, _directory);

        Assert.Contains("active payload", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-1.reg")));
        Assert.Contains("disabled payload", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-2.reg")));
        Assert.Contains("dword:0000002a", await File.ReadAllTextAsync(Path.Combine(snapshot, "entry-1.reg")));
        string instructions = await File.ReadAllTextAsync(Path.Combine(snapshot, "README.txt"));
        Assert.Contains(Active, instructions);
        Assert.Contains(Disabled, instructions);
        AssertMissing(Active);
        AssertMissing(Disabled);
    }

    [Fact]
    public async Task FailureOfSecondExportPreventsFirstDeletion()
    {
        RegistryEx.SetValue(Active, "", "must survive");

        await Assert.ThrowsAsync<IOException>(() =>
            RegistryBackup.DeleteAsync(new[] { Active, Disabled }, _directory));

        Assert.Equal("must survive", RegistryEx.GetValue(Active, ""));
        string snapshot = Assert.Single(Directory.GetDirectories(_directory));
        Assert.True(File.Exists(Path.Combine(snapshot, "entry-1.reg")));
        Assert.False(File.Exists(Path.Combine(snapshot, "entry-2.reg")));
    }

    [Fact]
    public async Task UnusableBackupDirectoryPreventsDeletion()
    {
        RegistryEx.SetValue(Active, "", "must survive");
        string file = Path.Combine(_directory, "not-a-directory");
        await File.WriteAllTextAsync(file, "occupied");

        await Assert.ThrowsAnyAsync<IOException>(() =>
            RegistryBackup.DeleteAsync(new[] { Active }, file));

        Assert.Equal("must survive", RegistryEx.GetValue(Active, ""));
    }

    [Fact]
    public async Task RepeatedDeletionsProduceSeparateSnapshots()
    {
        RegistryEx.SetValue(Active, "", "first");
        string first = await RegistryBackup.DeleteAsync(new[] { Active }, _directory);
        RegistryEx.SetValue(Active, "", "second");
        string second = await RegistryBackup.DeleteAsync(new[] { Active }, _directory);

        Assert.NotEqual(first, second);
        Assert.Contains("first", await File.ReadAllTextAsync(Path.Combine(first, "entry-1.reg")));
        Assert.Contains("second", await File.ReadAllTextAsync(Path.Combine(second, "entry-1.reg")));
    }

    [Fact]
    public async Task DuplicatePathsAreExportedOnlyOnce()
    {
        RegistryEx.SetValue(Active, "", "value");
        string snapshot = await RegistryBackup.DeleteAsync(new[] { Active, Active.ToUpperInvariant() }, _directory);
        Assert.Single(Directory.GetFiles(snapshot, "*.reg"));
        AssertMissing(Active);
    }

    [Fact]
    public async Task EmptyPathListDoesNotCreateSnapshot()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            RegistryBackup.DeleteAsync(Array.Empty<string>(), _directory));
        Assert.Empty(Directory.GetDirectories(_directory));
    }

    private static void AssertMissing(string path)
    {
        using var key = RegistryEx.GetRegistryKey(path);
        Assert.Null(key);
    }

    public void Dispose()
    {
        RegistryEx.DeleteKeyTree(_root);
        Directory.Delete(_directory, recursive: true);
    }
}
