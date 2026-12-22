using SMBLibrary;
using SMBLibrary.Client;
using FileAttributes = SMBLibrary.FileAttributes;

namespace dpOnDotnet.Media.Smb;

internal sealed class SmbHandle : IDisposable
{
    private const AccessMask ReadAccess = AccessMask.GENERIC_READ | AccessMask.SYNCHRONIZE;
    private const AccessMask WriteAccess = AccessMask.GENERIC_WRITE | AccessMask.SYNCHRONIZE;
    private const AccessMask ChangeAccess = AccessMask.DELETE | AccessMask.GENERIC_READ | AccessMask.SYNCHRONIZE;

    private readonly ISMBFileStore store;
    private readonly object handle;

    private SmbHandle(ISMBFileStore store, object handle)
    {
        this.store = store;
        this.handle = handle;
    }

    public static SmbHandle? OpenFile(ISMBFileStore store, string path) =>
        TryOpen(store, path, ReadAccess, CreateDisposition.FILE_OPEN, CreateOptions.FILE_NON_DIRECTORY_FILE);

    public static SmbHandle? OpenDirectory(ISMBFileStore store, string path) =>
        TryOpen(store, path, ReadAccess, CreateDisposition.FILE_OPEN, CreateOptions.FILE_DIRECTORY_FILE);

    public static SmbHandle? OpenForChange(ISMBFileStore store, string path, bool directory) =>
        TryOpen(store, path, ChangeAccess, CreateDisposition.FILE_OPEN,
            directory ? CreateOptions.FILE_DIRECTORY_FILE : CreateOptions.FILE_NON_DIRECTORY_FILE);

    public static SmbHandle CreateFile(ISMBFileStore store, string path) =>
        TryOpen(store, path, WriteAccess, CreateDisposition.FILE_OVERWRITE_IF, CreateOptions.FILE_NON_DIRECTORY_FILE)
        ?? throw new SmbStatusException(NTStatus.STATUS_OBJECT_PATH_NOT_FOUND);

    public static void CreateDirectory(ISMBFileStore store, string path)
    {
        using var created = TryOpen(store, path, ReadAccess, CreateDisposition.FILE_OPEN_IF, CreateOptions.FILE_DIRECTORY_FILE)
            ?? throw new SmbStatusException(NTStatus.STATUS_OBJECT_PATH_NOT_FOUND);
    }

    public FileNetworkOpenInformation Describe()
    {
        Require(store.GetFileInformation(out var information, handle, FileInformationClass.FileNetworkOpenInformation));
        return (FileNetworkOpenInformation)information;
    }

    public IEnumerable<FileDirectoryInformation> Entries()
    {
        var status = store.QueryDirectory(out var entries, handle, "*", FileInformationClass.FileDirectoryInformation);
        if (status != NTStatus.STATUS_NO_MORE_FILES)
        {
            Require(status);
        }

        return entries.Cast<FileDirectoryInformation>().Where(entry => entry.FileName is not ("." or ".."));
    }

    public int Read(Span<byte> target, long offset)
    {
        var status = store.ReadFile(out var data, handle, offset, (int)Math.Min(target.Length, store.MaxReadSize));
        if (status == NTStatus.STATUS_END_OF_FILE)
        {
            return 0;
        }

        Require(status);
        data.CopyTo(target);
        return data.Length;
    }

    public void Write(ReadOnlySpan<byte> source, long offset)
    {
        while (!source.IsEmpty)
        {
            var chunk = source[..(int)Math.Min(source.Length, store.MaxWriteSize)].ToArray();
            Require(store.WriteFile(out var written, handle, offset, chunk));
            if (written <= 0)
            {
                throw new SmbStatusException(NTStatus.STATUS_DISK_FULL);
            }

            source = source[written..];
            offset += written;
        }
    }

    public void Rename(string newPath, bool replace) =>
        Require(store.SetFileInformation(handle, new FileRenameInformationType2 { FileName = newPath, ReplaceIfExists = replace }));

    public void DeleteOnClose() =>
        Require(store.SetFileInformation(handle, new FileDispositionInformation { DeletePending = true }));

    public void Dispose() => store.CloseFile(handle);

    private static SmbHandle? TryOpen(ISMBFileStore store, string path, AccessMask access, CreateDisposition disposition,
        CreateOptions options)
    {
        var status = store.CreateFile(out var handle, out _, path, access, FileAttributes.Normal,
            ShareAccess.Read | ShareAccess.Write | ShareAccess.Delete, disposition,
            options | CreateOptions.FILE_SYNCHRONOUS_IO_NONALERT, null);
        if (status is NTStatus.STATUS_OBJECT_NAME_NOT_FOUND or NTStatus.STATUS_OBJECT_PATH_NOT_FOUND
            or NTStatus.STATUS_NO_SUCH_FILE or NTStatus.STATUS_FILE_IS_A_DIRECTORY or NTStatus.STATUS_NOT_A_DIRECTORY)
        {
            return null;
        }

        Require(status);
        return new SmbHandle(store, handle);
    }

    private static void Require(NTStatus status)
    {
        if (status != NTStatus.STATUS_SUCCESS)
        {
            throw new SmbStatusException(status);
        }
    }
}
