namespace dpOnDotnet.Settings;

public enum AudioMode { Aac, Original, Ac3 }

public enum StereoDownmix { Standard, DialogueFocused }

public enum EncoderFallback { None, CompatibleH264 }

public sealed record QualityPreset(string Name, int ShortEdge, int VideoBitrateKbps, int MaxRateKbps, int BufSizeKbps, int AudioBitrateKbps, bool Enabled);

public sealed record EncodingSettings
{
    public IReadOnlyList<QualityPreset> Presets { get; init; } = DefaultPresets;
    public int DefaultMaxShortEdge { get; init; } = 1080;
    public bool EnableHevc { get; init; }
    public bool EnableAv1 { get; init; }
    public bool EnableHdr { get; init; } = true;
    public bool HdrCheckedByDefault { get; init; }
    public EncoderFallback EncoderFallback { get; init; } = EncoderFallback.CompatibleH264;
    public IReadOnlyList<AudioMode> AudioModes { get; init; } = [AudioMode.Aac, AudioMode.Original, AudioMode.Ac3];
    public AudioMode DefaultAudioMode { get; init; } = AudioMode.Aac;
    public StereoDownmix StereoDownmix { get; init; } = StereoDownmix.Standard;
    public bool LoudnessNormalization { get; init; }
    public double LoudnessTargetLufs { get; init; } = -16;
    public int SegmentSeconds { get; init; } = 6;
    public long MaxUploadBytes { get; init; } = 20L * 1024 * 1024 * 1024;
    public int ConcurrentJobs { get; init; } = 1;
    public int FfmpegThreads { get; init; }
    public int JobTimeoutMinutes { get; init; } = 720;
    public int StagingRetentionHours { get; init; } = 24;
    public bool IncludeOutroByDefault { get; init; } = true;

    public static IReadOnlyList<QualityPreset> DefaultPresets { get; } =
    [
        new("360p", 360, 800, 900, 1600, 96, true),
        new("480p", 480, 1400, 1500, 2800, 128, true),
        new("720p", 720, 2200, 2400, 4400, 128, true),
        new("1080p", 1080, 2800, 3000, 6000, 160, true),
        new("1440p", 1440, 6000, 6500, 12000, 192, false),
        new("2160p", 2160, 12000, 13000, 24000, 192, false),
    ];
}

public sealed record VersionedSettings(int Version, EncodingSettings Settings, string Actor, DateTimeOffset CreatedAt);

public sealed record AuditEntry(long Id, DateTimeOffset At, string Actor, string Action, string Target, string Outcome, string? Detail);

public interface ISettingsStore
{
    Task<VersionedSettings> CurrentAsync(CancellationToken ct);
    Task<IReadOnlyList<VersionedSettings>> HistoryAsync(int limit, CancellationToken ct);
    Task<VersionedSettings> SaveAsync(EncodingSettings settings, int expectedVersion, string actor, CancellationToken ct);
    Task<VersionedSettings> RollbackAsync(int version, int expectedVersion, string actor, CancellationToken ct);
}

public sealed record AuditFilter(string? Text = null, string? Outcome = null, DateOnly? From = null, DateOnly? To = null);

public interface IAuditLog
{
    Task WriteAsync(string actor, string action, string target, string outcome, string? detail, CancellationToken ct);
    Task<IReadOnlyList<AuditEntry>> SearchAsync(AuditFilter filter, int limit, int offset, CancellationToken ct);
    Task<IReadOnlyList<string>> OutcomesAsync(CancellationToken ct);
}
