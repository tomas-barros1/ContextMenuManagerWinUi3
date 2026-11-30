using System.Xml.Linq;
using Xunit;

namespace ContextMenuManager.Tests;

// Configuration checks, not visual UI tests.
public sealed class IconConfigurationTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void IconIsIncludedInBuildAndPublishOutput()
    {
        var project = XDocument.Load(Fixture("App.csproj"));
        var icon = Assert.Single(project.Descendants("Content").Where(element =>
            (string?)element.Attribute("Include") == @"Assets\ContextMenuManager.ico"));
        Assert.Equal("PreserveNewest", (string?)icon.Attribute("CopyToOutputDirectory"));
        Assert.Equal("PreserveNewest", (string?)icon.Attribute("CopyToPublishDirectory"));
        Assert.Equal(@"Assets\ContextMenuManager.ico", project.Descendants("ApplicationIcon").Single().Value);
    }

    [Fact]
    public void WindowExplicitlySetsItsRuntimeIcon()
    {
        string source = File.ReadAllText(Fixture("MainWindow.txt"));
        Assert.Contains("AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, \"Assets\", \"ContextMenuManager.ico\"))", source);
    }

    [Fact]
    public void IconContainsValidImageRanges()
    {
        byte[] data = File.ReadAllBytes(Fixture("ContextMenuManager.ico"));
        Assert.Equal(0, BitConverter.ToUInt16(data, 0));
        Assert.Equal(1, BitConverter.ToUInt16(data, 2));
        int count = BitConverter.ToUInt16(data, 4);
        Assert.True(count > 0);
        Assert.True(data.Length >= 6 + count * 16);
        for (int i = 0; i < count; i++)
        {
            int entry = 6 + i * 16;
            uint size = BitConverter.ToUInt32(data, entry + 8);
            uint offset = BitConverter.ToUInt32(data, entry + 12);
            Assert.True(size > 0);
            Assert.True(offset >= 6 + count * 16);
            Assert.True((ulong)offset + size <= (ulong)data.Length);
        }
    }
}
