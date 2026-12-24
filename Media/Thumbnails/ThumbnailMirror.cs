namespace dpOnDotnet.Media.Thumbnails;

internal sealed class ThumbnailMirror(string directory, IMediaFiles files)
{
    public MediaFile? Find(string projectId)
    {
        var copy = new FileInfo(PathOf(projectId));
        return copy.Exists ? new MediaFile(projectId, copy.Length, copy.LastWriteTimeUtc, copy.FullName) : null;
    }

    public MediaFile Store(string projectId, MediaFile source)
    {
        if (Find(projectId) is { } current && current.Length == source.Length && current.LastWriteUtc == source.LastWriteUtc)
        {
            return current;
        }

        Directory.CreateDirectory(directory);
        var incoming = Path.Combine(directory, $"{Guid.NewGuid():N}.incoming");
        try
        {
            using (var remote = files.OpenRead(source))
            using (var local = File.Create(incoming))
            {
                remote.CopyTo(local);
            }

            File.SetLastWriteTimeUtc(incoming, source.LastWriteUtc);
            File.Move(incoming, PathOf(projectId), overwrite: true);
        }
        finally
        {
            File.Delete(incoming);
        }

        return source with { LocalPath = PathOf(projectId) };
    }

    public void Remove(string projectId)
    {
        if (Find(projectId) is { LocalPath: { } path })
        {
            File.Delete(path);
        }
    }

    private string PathOf(string projectId) => Path.Combine(directory, projectId + ".jpg");
}
