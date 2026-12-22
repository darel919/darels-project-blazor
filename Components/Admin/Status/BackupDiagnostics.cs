namespace dpOnDotnet.Components.Admin.Status;

public sealed record BackupReport(string Summary, DateTimeOffset? LastWrittenAt);

public static class BackupDiagnostics
{
    public static BackupReport Read(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return new BackupReport("Backup directory is not configured.", null);
        }

        try
        {
            return ReadNewest(new DirectoryInfo(directory));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return new BackupReport($"Backup directory could not be read ({exception.GetType().Name}).", null);
        }
    }

    private static BackupReport ReadNewest(DirectoryInfo folder)
    {
        if (!folder.Exists)
        {
            return new BackupReport("Backup directory is not reachable.", null);
        }

        var newest = folder.EnumerateFiles().OrderByDescending(file => file.LastWriteTimeUtc).FirstOrDefault();
        return newest is null
            ? new BackupReport("No backup file found.", null)
            : new BackupReport("Latest backup file found.", new DateTimeOffset(newest.LastWriteTimeUtc, TimeSpan.Zero));
    }
}
