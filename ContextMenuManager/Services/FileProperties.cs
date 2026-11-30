using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ContextMenuManager.Services;

/// <summary>Opens the native properties dialog; never runs the file's default verb.</summary>
public static class FileProperties
{
    internal const uint InvokeIdList = 0x0000000C;
    internal const uint NoAsync = 0x00000100;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct ShellExecuteInfo
    {
        public uint Size;
        public uint Mask;
        public nint Owner;
        public string? Verb;
        public string? File;
        public string? Parameters;
        public string? Directory;
        public int Show;
        public nint Instance;
        public nint IdList;
        public string? Class;
        public nint ClassKey;
        public uint HotKey;
        public nint IconOrMonitor;
        public nint Process;
    }

    [DllImport("shell32.dll", EntryPoint = "ShellExecuteExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

    internal static ShellExecuteInfo CreateRequest(string? filePath, nint owner)
    {
        string path = EntryInspection.RequireExistingFile(filePath);
        return new ShellExecuteInfo
        {
            Size = (uint)Marshal.SizeOf<ShellExecuteInfo>(),
            Mask = InvokeIdList | NoAsync,
            Owner = owner,
            Verb = "properties",
            File = path,
            Show = 1, // SW_SHOWNORMAL
        };
    }

    // Call from the UI's STA thread so shell extensions can create their dialogs.
    public static void Show(string? filePath, nint owner)
    {
        ShellExecuteInfo request = CreateRequest(filePath, owner);
        if (!ShellExecuteEx(ref request)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
