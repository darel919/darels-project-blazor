namespace dpOnDotnet.Import;

internal static class ImportMediaCheck
{
    public static MediaReport Check(Func<string, bool> exists, string thumbnailsDirectory, IEnumerable<string> selfHostedIds)
    {
        var missingMaster = new List<string>();
        var missingThumbnail = new List<string>();
        foreach (var id in selfHostedIds)
        {
            if (!exists($"{id}_master.m3u8"))
            {
                missingMaster.Add(id);
            }

            if (!exists($"{thumbnailsDirectory}/{id}.jpg") && !exists($"{id}_720p.jpg"))
            {
                missingThumbnail.Add(id);
            }
        }

        return new MediaReport(missingMaster, missingThumbnail);
    }
}
