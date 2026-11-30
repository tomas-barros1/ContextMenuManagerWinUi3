using System.Runtime.InteropServices;
using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class FilePropertiesTests
{
    [Fact]
    public void RequestUsesPropertiesVerbAndOwnerWithoutExecutingFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"PropertiesTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "test with spaces & 日本語.dll");
        try
        {
            File.WriteAllText(file, "Not an executable");
            var request = FileProperties.CreateRequest(file, (nint)1234);
            Assert.Equal("properties", request.Verb);
            Assert.Equal(file, request.File);
            Assert.Equal((nint)1234, request.Owner);
            Assert.Equal((uint)Marshal.SizeOf<FileProperties.ShellExecuteInfo>(), request.Size);
            Assert.Equal(FileProperties.InvokeIdList | FileProperties.NoAsync, request.Mask);
            Assert.Equal(1, request.Show);
            Assert.Null(request.Parameters);
            Assert.Equal(nint.Zero, request.Process);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void StructureMatchesNativeLayout()
    {
        Assert.Equal(nint.Size == 8 ? 112 : 60, Marshal.SizeOf<FileProperties.ShellExecuteInfo>());
        Assert.Equal((nint)8, Marshal.OffsetOf<FileProperties.ShellExecuteInfo>(nameof(FileProperties.ShellExecuteInfo.Owner)));
    }

    [Fact]
    public void MissingFileIsRejectedBeforeNativeCall() =>
        Assert.Throws<FileNotFoundException>(() => FileProperties.Show(
            Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.exe"), nint.Zero));

    [Fact]
    public void DirectoryIsRejected() =>
        Assert.Throws<FileNotFoundException>(() => FileProperties.CreateRequest(Path.GetTempPath(), nint.Zero));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingPathIsRejected(string? path) =>
        Assert.ThrowsAny<ArgumentException>(() => FileProperties.CreateRequest(path, nint.Zero));
}
