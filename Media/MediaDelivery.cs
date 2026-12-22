namespace dpOnDotnet.Media;

internal sealed class MediaDelivery(IMediaStorage storage, MediaAccessGate gate)
{
    private const string ThumbnailContentType = "image/jpeg";

    public async Task<IResult> SegmentAsync(HttpContext http, string requested, CancellationToken ct)
    {
        var legacy = MediaNames.ParseLegacy(requested);
        if (legacy is null)
        {
            return Results.NotFound();
        }

        var access = await gate.GrantAsync(http.User, legacy.ProjectId, ct);
        return access is { } granted
            ? Deliver(http, granted, legacy.FileName, storage.ResolveLegacyFile(legacy.FileName), versioned: false)
            : Results.NotFound();
    }

    public async Task<IResult> AssetAsync(HttpContext http, string projectId, int version, string path, CancellationToken ct)
    {
        if (!MediaNames.IsSafeId(projectId) || version < 1 || !MediaNames.IsSafeRelativePath(path))
        {
            return Results.NotFound();
        }

        var access = await gate.GrantAsync(http.User, projectId, ct);
        return access is { } granted
            ? Deliver(http, granted, path, storage.ResolveAssetFile(projectId, version, path), versioned: true)
            : Results.NotFound();
    }

    public async Task<IResult> ThumbnailAsync(HttpContext http, string? projectId, CancellationToken ct)
    {
        if (!MediaNames.IsSafeId(projectId))
        {
            return Results.NotFound();
        }

        var access = await gate.GrantAsync(http.User, projectId, ct);
        if (access is not { } granted)
        {
            return Results.NotFound();
        }

        var file = storage.ResolveThumbnail(projectId);
        if (file is not null)
        {
            return MediaResults.Thumbnail(http, storage, file, ThumbnailContentType, granted);
        }

        if (!storage.IsMounted())
        {
            return ServiceUnavailableResult.Create(http);
        }

        return granted == MediaAccess.Public ? MediaResults.Placeholder(http) : Results.NotFound();
    }

    private IResult Deliver(HttpContext http, MediaAccess access, string name, MediaFile? file, bool versioned)
    {
        var contentType = MediaContentTypes.For(name);
        if (contentType is null)
        {
            return Results.NotFound();
        }

        if (file is null)
        {
            return storage.IsMounted() ? Results.NotFound() : ServiceUnavailableResult.Create(http);
        }

        return MediaResults.File(http, storage, file, contentType, access, MediaContentTypes.IsPlaylist(name), versioned);
    }
}
