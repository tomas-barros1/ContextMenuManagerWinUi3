using System.Xml.Linq;
using Xunit;

namespace ContextMenuManager.Tests;

// Layout contracts catch clipped icon regressions; manual rendering checks remain required.
public sealed class ToolbarIconTests
{
    [Theory]
    [InlineData("NewItemButton", "OnNew")]
    [InlineData("RefreshButton", "OnRefresh")]
    public void CompactButtonsHaveRoomForFontIndependentIcons(string uid, string handler)
    {
        var page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ShellItemsPage.xaml"));
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var button = Assert.Single(page.Descendants(ui + "Button"), element =>
            (string?)element.Attribute(xaml + "Uid") == uid);
        Assert.Equal("40", (string?)button.Attribute("Width"));
        Assert.Equal("40", (string?)button.Attribute("Height"));
        Assert.Equal("0", (string?)button.Attribute("Padding"));
        Assert.Equal("0", (string?)button.Attribute("MinWidth"));
        Assert.Equal(handler, (string?)button.Attribute("Click"));
        var icon = Assert.Single(button.Elements(ui + (uid == "RefreshButton" ? "Path" : "PathIcon")));
        if (uid == "RefreshButton")
        {
            Assert.Equal("Uniform", (string?)icon.Attribute("Stretch"));
            Assert.Equal("{Binding Foreground, ElementName=RefreshButton}", (string?)icon.Attribute("Fill"));
        }
        Assert.Equal("16", (string?)icon.Attribute("Width"));
        Assert.Equal("16", (string?)icon.Attribute("Height"));
        Assert.False(string.IsNullOrWhiteSpace((string?)icon.Attribute("Data")));
    }
}
