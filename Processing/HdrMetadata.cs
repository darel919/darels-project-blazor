namespace dpOnDotnet.Processing;

public sealed record MasteringDisplay(int GreenX, int GreenY, int BlueX, int BlueY, int RedX, int RedY, int WhiteX, int WhiteY,
    int MaxLuminance, int MinLuminance);

public sealed record ContentLight(int MaxContentLight, int MaxFrameAverageLight);

public sealed record HdrMetadata(MasteringDisplay? Mastering, ContentLight? ContentLight);
