namespace ContextMenuManager.Services;

/// <summary>Backs up every affected registry tree before deleting any of them.</summary>
public static class RegistryBackup
{
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ContextMenuManager", "Backups");

    public static async Task<string> DeleteAsync(IEnumerable<string> registryPaths, string backupDirectory)
    {
        string[] paths = registryPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (paths.Length == 0) throw new ArgumentException("No registry paths were supplied.", nameof(registryPaths));
        foreach (string path in paths) ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);

        string snapshotDirectory = Path.Combine(backupDirectory,
            $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(snapshotDirectory);

        // Do not delete anything until every export has succeeded. Keep any completed
        // exports on failure so they remain available for inspection/recovery.
        for (int i = 0; i < paths.Length; i++)
        {
            await RegistryExport.ExportAsync(paths[i],
                Path.Combine(snapshotDirectory, $"entry-{i + 1}.reg"));
        }

        await File.WriteAllTextAsync(Path.Combine(snapshotDirectory, "README.txt"),
            "ContextMenuManager backup before deletion\n" +
            $"Created (UTC): {DateTime.UtcNow:O}\n\n" +
            string.Join("\n", paths.Select((path, i) => $"entry-{i + 1}.reg: {path}")) +
            "\n\nTo restore, review and import the .reg files using Windows Registry Editor.\n" +
            "Import merges values into the registry; it does not remove newly added values or keys.\n" +
            "If both active and disabled ShellEx locations were backed up, review them before restoring.\n");

        // Deletion is not transactional. If one deletion fails, keep all backups.
        await Task.Run(() =>
        {
            foreach (string path in paths) RegistryEx.DeleteKeyTree(path);
        });
        return snapshotDirectory;
    }
}
