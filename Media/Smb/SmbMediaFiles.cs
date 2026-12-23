using SMBLibrary;
using SMBLibrary.Client;
using FileAttributes = SMBLibrary.FileAttributes;

namespace dpOnDotnet.Media.Smb;

public sealed class SmbMediaFiles : IMediaFiles, IDisposable
{
    private const string CheckoutDirectory = "dp-checkout";
    private const string IncomingSuffix = ".incoming";

    private readonly SmbSessions sessions;
    private readonly string prefix;

    public SmbMediaFiles(SmbOptions options, string workRoot, TimeProvider clock)
    {
        if (options.Share.Length == 0 || options.User.Length == 0 || options.Password.Length == 0)
        {
            throw new InvalidOperationException("Smb:Server is set, so Smb:Share, Smb:User and Smb:Password are required.");
        }

        sessions = new SmbSessions(options, clock);
        prefix = string.Join('\\', options.Path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries));
        WorkRoot = workRoot;
        var checkouts = Path.Combine(workRoot, CheckoutDirectory);
        if (Directory.Exists(checkouts))
        {
            Directory.Delete(checkouts, recursive: true);
        }

        Directory.CreateDirectory(checkouts);
    }

    public string WorkRoot { get; }

    public bool WorkIsOnTheStore => false;

    public string? Unavailability() => sessions.Run(store =>
    {
        using var root = SmbHandle.OpenDirectory(store, prefix);
        return root is null ? "The media folder was not found on the share." : null;
    });

    public MediaSpace Space() => sessions.Run(store =>
    {
        var status = store.GetFileSystemInformation(out var information, FileSystemInformationClass.FileFsFullSizeInformation);
        if (status != NTStatus.STATUS_SUCCESS)
        {
            throw new SmbStatusException(status);
        }

        var size = (FileFsFullSizeInformation)information;
        var unit = (long)size.SectorsPerAllocationUnit * size.BytesPerSector;
        return new MediaSpace(size.CallerAvailableAllocationUnits * unit, size.TotalAllocationUnits * unit);
    });

    public void VerifyWritable(string directoryKey) => sessions.Run(store =>
    {
        EnsureDirectory(store, directoryKey);
        var path = FullPath($"{directoryKey}/.write-probe-{Guid.NewGuid():N}.tmp");
        using (var marker = SmbHandle.CreateFile(store, path))
        {
            marker.Write([0], 0);
        }

        Delete(store, path, directory: false);
    });

    public MediaFile? Find(string key) => sessions.Run(store =>
    {
        using var file = SmbHandle.OpenFile(store, FullPath(key));
        var information = file?.Describe();
        return information is null
            ? null
            : new MediaFile(key, information.EndOfFile, (information.LastWriteTime ?? DateTime.UnixEpoch).ToUniversalTime());
    });

    public IReadOnlyList<MediaEntry> List(string directoryKey) => sessions.Run(store => Entries(store, FullPath(directoryKey))
        .Select(entry => new MediaEntry(entry.FileName, IsDirectory(entry), entry.EndOfFile))
        .ToList());

    public Stream OpenRead(MediaFile file) => new SmbReadStream(sessions, FullPath(file.Key), file.Length);

    public async Task<LocalCopy> CheckoutAsync(MediaFile file, CancellationToken ct)
    {
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(file.Key)}";
        var copy = new LocalCopy(Path.Combine(WorkRoot, CheckoutDirectory, name), temporary: true);
        try
        {
            await Task.Run(() => sessions.Run(store => Download(store, FullPath(file.Key), copy.Path, ct)), ct);
            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    public async Task<LocalCopy> KeepAsync(string localPath, string key, CancellationToken ct)
    {
        await Task.Run(() => sessions.Run(store =>
        {
            EnsureDirectory(store, Parent(key));
            var incoming = FullPath(key + IncomingSuffix);
            Upload(store, localPath, incoming, ct);
            Rename(store, incoming, FullPath(key), directory: false, replace: true);
        }), ct);
        return new LocalCopy(localPath, temporary: true);
    }

    public async Task PublishDirectoryAsync(string localDirectory, string key, CancellationToken ct)
    {
        var incoming = key + IncomingSuffix;
        var files = Directory.GetFiles(localDirectory, "*", SearchOption.AllDirectories)
            .Select(path => (Path: path, Key: $"{incoming}/{Path.GetRelativePath(localDirectory, path).Replace('\\', '/')}"))
            .ToList();
        await Task.Run(() => sessions.Run(store =>
        {
            DeleteTree(store, FullPath(incoming));
            EnsureDirectory(store, incoming);
            foreach (var directory in files.Select(file => Parent(file.Key)).Distinct())
            {
                EnsureDirectory(store, directory);
            }

            foreach (var file in files)
            {
                Upload(store, file.Path, FullPath(file.Key), ct);
            }

            Rename(store, FullPath(incoming), FullPath(key), directory: true, replace: false);
        }), ct);
        Directory.Delete(localDirectory, recursive: true);
    }

    public void Dispose() => sessions.Dispose();

    private string FullPath(string key)
    {
        var relative = key.Replace('/', '\\');
        return prefix.Length == 0 || relative.Length == 0 ? prefix + relative : $"{prefix}\\{relative}";
    }

    private void EnsureDirectory(ISMBFileStore store, string key)
    {
        var segments = key.Split('/');
        for (var depth = 1; depth <= segments.Length; depth++)
        {
            SmbHandle.CreateDirectory(store, FullPath(string.Join('/', segments[..depth])));
        }
    }

    private static string Parent(string key) => key[..key.LastIndexOf('/')];

    private static bool IsDirectory(FileDirectoryInformation entry) => entry.FileAttributes.HasFlag(FileAttributes.Directory);

    private static List<FileDirectoryInformation> Entries(ISMBFileStore store, string path)
    {
        using var directory = SmbHandle.OpenDirectory(store, path);
        return directory?.Entries().Where(entry => !entry.FileAttributes.HasFlag(FileAttributes.ReparsePoint)).ToList() ?? [];
    }

    private static void Download(ISMBFileStore store, string source, string target, CancellationToken ct)
    {
        using var remote = SmbHandle.OpenFile(store, source) ?? throw new FileNotFoundException("The media file was removed.");
        using var local = File.Create(target);
        var buffer = new byte[store.MaxReadSize];
        int read;
        while ((read = remote.Read(buffer, local.Position)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            local.Write(buffer, 0, read);
        }
    }

    private static void Upload(ISMBFileStore store, string source, string target, CancellationToken ct)
    {
        using var local = File.OpenRead(source);
        using var remote = SmbHandle.CreateFile(store, target);
        var buffer = new byte[store.MaxWriteSize];
        int read;
        while ((read = local.Read(buffer)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            remote.Write(buffer.AsSpan(0, read), local.Position - read);
        }
    }

    private static void Rename(ISMBFileStore store, string source, string target, bool directory, bool replace)
    {
        using var entry = SmbHandle.OpenForChange(store, source, directory)
            ?? throw new SmbStatusException(NTStatus.STATUS_OBJECT_NAME_NOT_FOUND);
        entry.Rename(target, replace);
    }

    private static void Delete(ISMBFileStore store, string path, bool directory)
    {
        using var entry = SmbHandle.OpenForChange(store, path, directory);
        entry?.DeleteOnClose();
    }

    private static void DeleteTree(ISMBFileStore store, string path)
    {
        foreach (var entry in Entries(store, path))
        {
            var child = $"{path}\\{entry.FileName}";
            if (IsDirectory(entry))
            {
                DeleteTree(store, child);
            }
            else
            {
                Delete(store, child, directory: false);
            }
        }

        Delete(store, path, directory: true);
    }
}
