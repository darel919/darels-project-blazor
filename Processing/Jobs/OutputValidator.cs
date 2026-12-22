using dpOnDotnet.Processing;

namespace dpOnDotnet.Processing.Jobs;

public sealed class OutputValidator
{
    public const string MasterName = "master.m3u8";

    public async Task ValidateAsync(string stagingDirectory, EncodePlan plan, PackageResult result, CancellationToken ct)
    {
        if (result.DurationSeconds <= 0 || result.Width <= 0 || result.Height <= 0)
        {
            throw new JobFailure("The packaged output has no usable video.");
        }

        var masterPath = Path.Combine(stagingDirectory, MasterName);
        if (!File.Exists(masterPath))
        {
            throw new JobFailure("The packaged output is incomplete.");
        }

        var master = await File.ReadAllTextAsync(masterPath, ct);
        var variants = HlsPlaylist.ReadVariants(master);
        EnsureRenditionsMatch(variants, plan);
        foreach (var variant in variants)
        {
            await ValidatePlaylistAsync(stagingDirectory, variant.Uri, ct);
        }

        foreach (var mediaUri in HlsPlaylist.ReadMediaUris(master))
        {
            await ValidatePlaylistAsync(stagingDirectory, mediaUri, ct);
        }
    }

    private static void EnsureRenditionsMatch(IReadOnlyList<HlsVariant> variants, EncodePlan plan)
    {
        var packaged = variants.Select(variant => $"{variant.Width}x{variant.Height}").Distinct().Order().ToList();
        var planned = plan.Videos.Select(rendition => $"{rendition.Width}x{rendition.Height}").Distinct().Order().ToList();
        if (!packaged.SequenceEqual(planned))
        {
            throw new JobFailure("The packaged renditions do not match the selected options.");
        }
    }

    private static async Task ValidatePlaylistAsync(string stagingDirectory, string uri, CancellationToken ct)
    {
        var playlistPath = HlsPlaylist.ResolveInside(stagingDirectory, uri);
        if (!File.Exists(playlistPath))
        {
            throw new JobFailure("A rendition playlist is missing.");
        }

        var text = await File.ReadAllTextAsync(playlistPath, ct);
        if (!HlsPlaylist.IsVod(text))
        {
            throw new JobFailure("A rendition playlist is incomplete.");
        }

        var directory = Path.GetDirectoryName(playlistPath)!;
        foreach (var segment in HlsPlaylist.ReadSegmentUris(text))
        {
            if (!File.Exists(HlsPlaylist.ResolveInside(directory, segment)))
            {
                throw new JobFailure("A rendition references a missing segment.");
            }
        }
    }
}
