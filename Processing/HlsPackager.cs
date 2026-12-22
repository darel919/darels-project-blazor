using dpOnDotnet.Processing.Packaging;

namespace dpOnDotnet.Processing;

public sealed class HlsPackager(ProcessingOptions options) : IHlsPackager
{
    public async Task<PackageResult> PackageAsync(PackageRequest request, Action<string, double?> progress, CancellationToken ct)
    {
        PlanRules.Validate(request);
        var session = await PackageSession.StartAsync(request, options, progress, ct);
        await RenditionEncoder.EncodeVideosAsync(session, ct);
        await RenditionEncoder.EncodeAudiosAsync(session, ct);
        await RenditionEncoder.ExtractSubtitlesAsync(session, ct);
        return await PackageValidator.ValidateAsync(session, ct);
    }

    public Task CreateThumbnailAsync(string sourcePath, SourceInfo source, string outputPath, CancellationToken ct) =>
        ThumbnailRenderer.RenderAsync(options, sourcePath, source, outputPath, ct);
}
