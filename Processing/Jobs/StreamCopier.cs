using System.Buffers;
using System.Security.Cryptography;

namespace dpOnDotnet.Processing.Jobs;

public static class StreamCopier
{
    public static async Task<long> CopyAsync(Stream source, Stream destination, long maxBytes, IncrementalHash? hash,
        CancellationToken ct)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(JobLimits.CopyBufferBytes);
        try
        {
            return await CopyChunksAsync(source, destination, maxBytes, hash, buffer, ct);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task<long> CopyChunksAsync(Stream source, Stream destination, long maxBytes, IncrementalHash? hash,
        byte[] buffer, CancellationToken ct)
    {
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(), ct);
            if (read == 0)
            {
                return total;
            }

            if (read > maxBytes - total)
            {
                throw new PayloadTooLargeException("The upload exceeded its limit.");
            }

            hash?.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
            total += read;
        }
    }
}
