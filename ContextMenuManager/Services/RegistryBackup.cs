namespace ContextMenuManager.Services;

/// <summary>Backs up every affected registry tree before applying a mutation.</summary>
public static class RegistryBackup
{
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ContextMenuManager", "Backups");

    public static Task<string> DeleteAsync(IEnumerable<string> registryPaths, string backupDirectory)
    {
        string[] paths = registryPaths.ToArray();
        return ExecuteAsync(paths, backupDirectory, "deletion", () =>
        {
            foreach (string path in paths) RegistryEx.DeleteKeyTree(path);
        });
    }

    public static async Task<string> ExecuteAsync(IEnumerable<string> registryPaths,
        string backupDirectory, string operation, Action mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        string[] paths = registryPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (paths.Length == 0) throw new ArgumentException("No registry paths were supplied.", nameof(registryPaths));
        foreach (string path in paths) ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);

        string snapshotDirectory = Path.Combine(backupDirectory,
            $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(snapshotDirectory);

        // Do not change anything until every export has succeeded. Keep any completed
        // exports on failure so they remain available for inspection/recovery.
        for (int i = 0; i < paths.Length; i++)
        {
            await RegistryExport.ExportAsync(paths[i],
                Path.Combine(snapshotDirectory, $"entry-{i + 1}.reg"));
        }

        await File.WriteAllTextAsync(Path.Combine(snapshotDirectory, "README.txt"),
            $"ContextMenuManager backup before {operation}\n" +
            $"Created (UTC): {DateTime.UtcNow:O}\n\n" +
            string.Join("\n", paths.Select((path, i) => $"entry-{i + 1}.reg: {path}")) +
            "\n\nTo restore, review and import the .reg files using Windows Registry Editor.\n" +
            "Import merges values into the registry; it does not remove newly added values or keys.\n" +
            "If both active and disabled ShellEx locations were backed up, review them before restoring.\n" +
            "After a visibility change, importing the original location does not remove the moved handler.\n" +
            "Review and remove any newly created counterpart before restoring the original location.\n");

        // Mutations are not transactional. If a mutation fails, keep all backups.
        await Task.Run(mutation);
        return snapshotDirectory;
    }
}
