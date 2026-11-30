using ContextMenuManager.Services;
using Microsoft.Win32;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class RegistryExportTests : IDisposable
{
    private readonly string _root = $@"HKEY_CURRENT_USER\Software\ContextMenuManager.Tests\{Guid.NewGuid():N}";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"Registry export ç {Guid.NewGuid():N}");
    private string Destination => Path.Combine(_directory, "backup ação.reg");

    public RegistryExportTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public async Task ExportsUnicodeValuesTypesAndSubkeys()
    {
        using (var key = RegistryEx.GetRegistryKey(_root, writable: true, create: true)!)
        {
            key.SetValue("", "Ação 日本語");
            key.SetValue("Number", 42, RegistryValueKind.DWord);
            key.SetValue("Binary", new byte[] { 0, 1, 255 }, RegistryValueKind.Binary);
            key.SetValue("Expandable", @"%TEMP%\test", RegistryValueKind.ExpandString);
            key.SetValue("Multiple", new[] { "one", "two" }, RegistryValueKind.MultiString);
            key.SetValue("Large", 42L, RegistryValueKind.QWord);
        }
        RegistryEx.SetValue($@"{_root}\Child", "Text", "child");

        await RegistryExport.ExportAsync(_root, Destination);

        byte[] bytes = await File.ReadAllBytesAsync(Destination);
        Assert.Equal((byte)0xff, bytes[0]);
        Assert.Equal((byte)0xfe, bytes[1]);
        string text = await File.ReadAllTextAsync(Destination);
        Assert.StartsWith("Windows Registry Editor Version 5.00", text);
        Assert.Contains($"[{_root}]", text);
        Assert.Contains("@=\"Ação 日本語\"", text);
        Assert.Contains("\"Number\"=dword:0000002a", text);
        Assert.Contains("\"Binary\"=hex:00,01,ff", text);
        Assert.Contains("\"Expandable\"=hex(2):", text);
        Assert.Contains("\"Multiple\"=hex(7):", text);
        Assert.Contains("\"Large\"=hex(b):", text);
        Assert.Contains($"[{_root}\\Child]", text);
        Assert.Contains("\"Text\"=\"child\"", text);
        Assert.Single(Directory.GetFiles(_directory));
        Assert.Equal("Ação 日本語", RegistryEx.GetValue(_root, ""));
    }

    [Fact]
    public async Task MissingKeyDoesNotOverwriteExistingFile()
    {
        await File.WriteAllTextAsync(Destination, "previous backup");
        await Assert.ThrowsAsync<IOException>(() => RegistryExport.ExportAsync(_root, Destination));
        Assert.Equal("previous backup", await File.ReadAllTextAsync(Destination));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task MissingKeyDoesNotLeaveAnEmptyBackup()
    {
        await Assert.ThrowsAsync<IOException>(() => RegistryExport.ExportAsync(_root, Destination));
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task SuccessfulExportReplacesExistingFile()
    {
        RegistryEx.SetValue(_root, "", "replacement");
        await File.WriteAllTextAsync(Destination, "previous backup");
        await RegistryExport.ExportAsync(_root, Destination);
        Assert.Contains("@=\"replacement\"", await File.ReadAllTextAsync(Destination));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task MissingDestinationDirectoryFailsWithoutChangingRegistry()
    {
        RegistryEx.SetValue(_root, "", "unchanged");
        await Assert.ThrowsAsync<IOException>(() => RegistryExport.ExportAsync(_root,
            Path.Combine(_directory, "missing", "backup.reg")));
        Assert.Equal("unchanged", RegistryEx.GetValue(_root, ""));
        Assert.Empty(Directory.GetFiles(_directory));
    }

    public void Dispose()
    {
        RegistryEx.DeleteKeyTree(_root);
        Directory.Delete(_directory, recursive: true);
    }
}
