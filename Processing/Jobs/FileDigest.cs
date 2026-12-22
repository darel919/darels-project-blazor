using System.Security.Cryptography;

namespace dpOnDotnet.Processing.Jobs;

public sealed record StreamDigest(long Bytes, string Sha256);

public static class FileDigest
{
    public static async Task<StreamDigest> ComputeAsync(string path, CancellationToken ct)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            JobLimits.CopyBufferBytes, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes = await StreamCopier.CopyAsync(file, Stream.Null, long.MaxValue, hash, ct);
        return new StreamDigest(bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }
}
