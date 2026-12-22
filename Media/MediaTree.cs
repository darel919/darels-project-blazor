namespace dpOnDotnet.Media;

internal sealed class MediaTree(string root)
{
    private const int MaxLinkHops = 16;

    public string? RealRoot()
    {
        var directory = new DirectoryInfo(root);
        if (!directory.Exists)
        {
            return null;
        }

        return directory.LinkTarget is null ? root : directory.ResolveLinkTarget(returnFinalTarget: true)?.FullName;
    }

    public string? FindFile(string relativePath)
    {
        if (!MediaNames.IsSafeRelativePath(relativePath) || RealRoot() is not { } realRoot)
        {
            return null;
        }

        var path = Walk(realRoot, relativePath.Split('/'), create: false, depth: 0);
        return path is not null && File.Exists(path) ? path : null;
    }

    public string EnsureDirectory(string relativeDirectory)
    {
        if (!MediaNames.IsSafeRelativePath(relativeDirectory))
        {
            throw new ArgumentException("Media directory must be a safe relative path.", nameof(relativeDirectory));
        }

        var realRoot = RealRoot() ?? throw new StorageUnavailableException("Media root is not mounted.");
        var path = Walk(realRoot, relativeDirectory.Split('/'), create: true, depth: 0);
        return path is not null && Directory.Exists(path)
            ? path
            : throw new InvalidOperationException("Media directory could not be created inside the media root.");
    }

    private static string? Walk(string realRoot, string[] segments, bool create, int depth)
    {
        if (depth > MaxLinkHops)
        {
            return null;
        }

        var current = realRoot;
        for (var index = 0; index < segments.Length; index++)
        {
            var next = Advance(realRoot, current, segments[index], index == segments.Length - 1, create, depth);
            if (next is null)
            {
                return null;
            }

            current = next;
        }

        return current;
    }

    private static string? Advance(string realRoot, string parent, string segment, bool isLast, bool create, int depth)
    {
        var path = Path.Join(parent, segment);
        FileSystemInfo entry = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        if (entry.LinkTarget is not null)
        {
            return FollowLink(realRoot, entry, create, depth);
        }

        if (entry is DirectoryInfo)
        {
            return path;
        }

        if (File.Exists(path))
        {
            return isLast ? path : null;
        }

        if (!create)
        {
            return null;
        }

        Directory.CreateDirectory(path);
        return path;
    }

    private static string? FollowLink(string realRoot, FileSystemInfo link, bool create, int depth)
    {
        var target = link.ResolveLinkTarget(returnFinalTarget: true);
        if (target is null)
        {
            return null;
        }

        var segments = RelativeSegments(realRoot, target.FullName);
        return segments is null ? null : Walk(realRoot, segments, create, depth + 1);
    }

    private static string[]? RelativeSegments(string realRoot, string path)
    {
        var relative = Path.GetRelativePath(realRoot, path);
        if (relative == ".")
        {
            return [];
        }

        var escapes = relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        if (escapes || Path.IsPathRooted(relative))
        {
            return null;
        }

        return relative.Split(Path.DirectorySeparatorChar);
    }
}
