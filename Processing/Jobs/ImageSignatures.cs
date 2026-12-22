namespace dpOnDotnet.Processing.Jobs;

public static class ImageSignatures
{
    public const int HeaderLength = 12;

    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool IsSupported(ReadOnlySpan<byte> header) =>
        header.StartsWith(Jpeg) || header.StartsWith(Png) || IsWebp(header);

    private static bool IsWebp(ReadOnlySpan<byte> header) =>
        header.Length >= HeaderLength && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8);
}
