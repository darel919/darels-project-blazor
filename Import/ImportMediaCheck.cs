namespace dpOnDotnet.Import;

internal static class ImportMediaCheck
{
    public static MediaReport Check(string root, string thumbnailsDirectory, IEnumerable<string> selfHostedIds)
    {
        var missingMaster = new List<string>();
        var missingThumbnail = new List<string>();
        foreach (var id in selfHostedIds)
        {
            if (!File.Exists(Path.Combine(root, $"{id}_master.m3u8")))
            {
                missingMaster.Add(id);
            }

            if (!HasThumbnail(root, thumbnailsDirectory, id))
            {
                missingThumbnail.Add(id);
            }
        }

        return new MediaReport(missingMaster, missingThumbnail);
    }

    private static bool HasThumbnail(string root, string thumbnailsDirectory, string id) =>
        File.Exists(Path.Combine(root, thumbnailsDirectory, $"{id}.jpg"))
        || File.Exists(Path.Combine(root, $"{id}_720p.jpg"));
}
