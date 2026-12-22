namespace dpOnDotnet.Media.Smb;

internal sealed class SmbReadStream(SmbSessions sessions, string path, long length) : Stream
{
    private const int ChunkBytes = 1024 * 1024;

    private byte[] buffer = [];
    private long bufferStart;
    private int bufferLength;
    private long position;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position
    {
        get => position;
        set => position = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public override int Read(byte[] target, int offset, int count) => Read(target.AsSpan(offset, count));

    public override int Read(Span<byte> target)
    {
        if (position >= length || target.IsEmpty)
        {
            return 0;
        }

        if (position < bufferStart || position >= bufferStart + bufferLength)
        {
            Fill();
        }

        var available = buffer.AsSpan((int)(position - bufferStart), (int)(bufferStart + bufferLength - position));
        var copied = Math.Min(available.Length, target.Length);
        available[..copied].CopyTo(target);
        position += copied;
        return copied;
    }

    public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => position + offset,
        _ => length + offset,
    };

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] source, int offset, int count) => throw new NotSupportedException();

    private void Fill()
    {
        var wanted = (int)Math.Min(ChunkBytes, length - position);
        if (buffer.Length < wanted)
        {
            buffer = new byte[wanted];
        }

        bufferStart = position;
        bufferLength = sessions.Run(store =>
        {
            using var file = SmbHandle.OpenFile(store, path) ?? throw new FileNotFoundException("The media file was removed.");
            return file.Read(buffer.AsSpan(0, wanted), bufferStart);
        });
        if (bufferLength == 0)
        {
            throw new EndOfStreamException("The media file is shorter than expected.");
        }
    }
}
