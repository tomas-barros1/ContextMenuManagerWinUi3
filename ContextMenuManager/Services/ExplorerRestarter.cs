using System.Diagnostics;

namespace ContextMenuManager.Services;

public static class ExplorerRestarter
{
    public static void Restart()
    {
        Restart(StopExplorer, StartExplorer);
    }

    public static void Restart(Action stopExplorer, Action startExplorer)
    {
        ArgumentNullException.ThrowIfNull(stopExplorer);
        ArgumentNullException.ThrowIfNull(startExplorer);

        stopExplorer();
        startExplorer();
    }

    private static void StopExplorer()
    {
        foreach (Process process in Process.GetProcessesByName("explorer"))
        {
            using (process)
            {
                process.Kill();
                process.WaitForExit();
            }
        }
    }

    private static void StartExplorer()
    {
        Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }
}
