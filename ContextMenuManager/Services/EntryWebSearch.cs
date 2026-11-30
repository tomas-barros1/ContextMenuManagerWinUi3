using System.Diagnostics;

namespace ContextMenuManager.Services;

public static class EntryWebSearch
{
    public static Uri CreateUri(string title, Guid handlerGuid = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        string query = title.Trim();
        if (handlerGuid != Guid.Empty) query += $" {handlerGuid:B}";
        return new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
    }

    public static void Open(string title, Guid handlerGuid = default)
    {
        Uri uri = CreateUri(title, handlerGuid);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = uri.AbsoluteUri,
            UseShellExecute = true,
        });
    }
}
