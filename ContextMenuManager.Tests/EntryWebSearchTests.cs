using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public sealed class EntryWebSearchTests
{
    [Theory]
    [InlineData("Open with Example")]
    [InlineData("Name & extra=value #fragment ?query /path")]
    [InlineData("Unicode 日本語 and accents é")]
    [InlineData("https://example.invalid/?q=value")]
    [InlineData("Quotes \" and percent %")]
    public void TitleIsEncodedAsOneQueryValue(string title)
    {
        Uri uri = EntryWebSearch.CreateUri(title);
        Assert.Equal("https", uri.Scheme);
        Assert.Equal("www.google.com", uri.Host);
        Assert.Equal("/search", uri.AbsolutePath);
        Assert.Equal(string.Empty, uri.Fragment);
        Assert.Equal("?q=" + Uri.EscapeDataString(title), uri.Query);
        Assert.Equal(title, Uri.UnescapeDataString(uri.Query[3..]));
    }

    [Fact]
    public void HandlerGuidIsIncludedWhenAvailable()
    {
        Guid guid = new("00021401-0000-0000-c000-000000000046");
        Uri uri = EntryWebSearch.CreateUri("  Shortcut handler  ", guid);
        Assert.Equal($"Shortcut handler {guid:B}", Uri.UnescapeDataString(uri.Query[3..]));
    }

    [Fact]
    public void EmptyGuidIsNotIncluded() =>
        Assert.Equal("Example", Uri.UnescapeDataString(EntryWebSearch.CreateUri(" Example ").Query[3..]));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void EmptySearchIsRejected(string title) =>
        Assert.Throws<ArgumentException>(() => EntryWebSearch.CreateUri(title));
}
