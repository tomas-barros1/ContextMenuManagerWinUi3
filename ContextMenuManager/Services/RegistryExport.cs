using System.Diagnostics;

namespace ContextMenuManager.Services;

/// <summary>Exports registry trees using Windows' native .reg serializer.</summary>
public static class RegistryExport
{
    public static async Task ExportAsync(string registryPath, string destination)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(registryPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        string fullPath = Path.GetFullPath(destination);
        // Export alongside the destination so a failed export never replaces an existing backup.
        string temporaryPath = Path.Combine(Path.GetDirectoryName(fullPath)!, $".registry-export-{Guid.NewGuid():N}.reg");
        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = Path.Combine(Environment.SystemDirectory, "reg.exe"),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            startInfo.ArgumentList.Add("export");
            startInfo.ArgumentList.Add(registryPath);
            startInfo.ArgumentList.Add(temporaryPath);
            startInfo.ArgumentList.Add("/y");

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start reg.exe.");
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                await Task.WhenAll(output, error);
                throw new TimeoutException("Registry export timed out.");
            }

            await Task.WhenAll(output, error);
            if (process.ExitCode != 0)
                throw new IOException($"reg.exe ({process.ExitCode}): {(await error).Trim()} {(await output).Trim()}".Trim());

            if (!File.Exists(temporaryPath) || new FileInfo(temporaryPath).Length == 0)
                throw new IOException("Registry export produced no data.");

            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
