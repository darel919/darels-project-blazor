namespace dpOnDotnet.Components.Admin.EncodingConfig;

public sealed class EncodingFormModel
{
    public int Version { get; set; }
    public List<PresetFormModel> Presets { get; set; } = [];
    public int DefaultMaxShortEdge { get; set; }
    public bool EnableHevc { get; set; }
    public bool EnableAv1 { get; set; }
    public bool EnableHdr { get; set; }
    public bool HdrCheckedByDefault { get; set; }
    public string EncoderFallback { get; set; } = "CompatibleH264";
    public bool AudioAac { get; set; }
    public bool AudioOriginal { get; set; }
    public bool AudioAc3 { get; set; }
    public string DefaultAudioMode { get; set; } = "Aac";
    public string StereoDownmix { get; set; } = "Standard";
    public bool LoudnessNormalization { get; set; }
    public double LoudnessTargetLufs { get; set; }
    public int SegmentSeconds { get; set; }
    public double MaxUploadGb { get; set; }
    public int ConcurrentJobs { get; set; }
    public int FfmpegThreads { get; set; }
    public int JobTimeoutMinutes { get; set; }
    public int StagingRetentionHours { get; set; }
    public bool IncludeOutroByDefault { get; set; }
    public string ReviewDigest { get; set; } = "";
    public bool ConfirmChanges { get; set; }

    public bool IsBound => Version > 0;
}

public sealed class PresetFormModel
{
    public string Name { get; set; } = "";
    public bool Enabled { get; set; }
    public int ShortEdge { get; set; }
    public int VideoBitrateKbps { get; set; }
    public int MaxRateKbps { get; set; }
    public int BufSizeKbps { get; set; }
    public int AudioBitrateKbps { get; set; }
}

public sealed class RollbackRequest
{
    public int Version { get; set; }
    public int ExpectedVersion { get; set; }
    public bool Confirm { get; set; }
}
