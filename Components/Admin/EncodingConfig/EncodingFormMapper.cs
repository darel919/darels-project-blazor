using dpOnDotnet.Components.Admin.Shared;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public sealed record EncodingDraft(EncodingSettings Settings, IReadOnlyList<string> Errors);

public static class EncodingFormMapper
{
    private const double UploadProbeCeiling = 1L << 41;

    public static EncodingFormModel From(VersionedSettings versioned)
    {
        var settings = versioned.Settings;
        return new EncodingFormModel
        {
            Version = versioned.Version,
            Presets = settings.Presets.Select(ToPresetForm).ToList(),
            DefaultMaxShortEdge = settings.DefaultMaxShortEdge,
            EnableHevc = settings.EnableHevc,
            EnableAv1 = settings.EnableAv1,
            EnableHdr = settings.EnableHdr,
            HdrCheckedByDefault = settings.HdrCheckedByDefault,
            EncoderFallback = settings.EncoderFallback.ToString(),
            AudioAac = settings.AudioModes.Contains(AudioMode.Aac),
            AudioOriginal = settings.AudioModes.Contains(AudioMode.Original),
            AudioAc3 = settings.AudioModes.Contains(AudioMode.Ac3),
            DefaultAudioMode = settings.DefaultAudioMode.ToString(),
            StereoDownmix = settings.StereoDownmix.ToString(),
            LoudnessNormalization = settings.LoudnessNormalization,
            LoudnessTargetLufs = settings.LoudnessTargetLufs,
            SegmentSeconds = settings.SegmentSeconds,
            MaxUploadGb = AdminFormat.ToGigabytes(settings.MaxUploadBytes),
            ConcurrentJobs = settings.ConcurrentJobs,
            FfmpegThreads = settings.FfmpegThreads,
            JobTimeoutMinutes = settings.JobTimeoutMinutes,
            StagingRetentionHours = settings.StagingRetentionHours,
            IncludeOutroByDefault = settings.IncludeOutroByDefault,
        };
    }

    public static EncodingDraft ToDraft(EncodingFormModel form, EncodingSettings current)
    {
        if (form.Presets.Count != current.Presets.Count)
        {
            return new EncodingDraft(current, ["The preset list changed. Reload the page and apply your edits again."]);
        }

        var errors = new List<string>();
        var choices = ParseChoices(form, current, errors);
        var settings = current with
        {
            Presets = current.Presets.Select((preset, index) => ApplyPreset(preset, form.Presets[index])).ToList(),
            DefaultMaxShortEdge = form.DefaultMaxShortEdge,
            EnableHevc = form.EnableHevc,
            EnableAv1 = form.EnableAv1,
            EnableHdr = form.EnableHdr,
            HdrCheckedByDefault = form.HdrCheckedByDefault,
            EncoderFallback = choices.EncoderFallback,
            AudioModes = AudioModesFrom(form),
            DefaultAudioMode = choices.DefaultAudioMode,
            StereoDownmix = choices.StereoDownmix,
            LoudnessNormalization = form.LoudnessNormalization,
            LoudnessTargetLufs = form.LoudnessTargetLufs,
            SegmentSeconds = form.SegmentSeconds,
            MaxUploadBytes = ToBytes(form.MaxUploadGb),
            ConcurrentJobs = form.ConcurrentJobs,
            FfmpegThreads = form.FfmpegThreads,
            JobTimeoutMinutes = form.JobTimeoutMinutes,
            StagingRetentionHours = form.StagingRetentionHours,
            IncludeOutroByDefault = form.IncludeOutroByDefault,
        };
        errors.AddRange(SettingsValidator.Validate(settings));
        return new EncodingDraft(settings, errors);
    }

    private sealed record EnumChoices(AudioMode DefaultAudioMode, EncoderFallback EncoderFallback, StereoDownmix StereoDownmix);

    private static EnumChoices ParseChoices(EncodingFormModel form, EncodingSettings current, List<string> errors)
    {
        var choices = new EnumChoices(current.DefaultAudioMode, current.EncoderFallback, current.StereoDownmix);
        if (!TryParseEnum(form.DefaultAudioMode, out AudioMode audioMode))
        {
            errors.Add("Choose a valid default audio mode.");
        }
        else
        {
            choices = choices with { DefaultAudioMode = audioMode };
        }

        if (!TryParseEnum(form.EncoderFallback, out EncoderFallback fallback))
        {
            errors.Add("Choose a valid encoder fallback.");
        }
        else
        {
            choices = choices with { EncoderFallback = fallback };
        }

        if (!TryParseEnum(form.StereoDownmix, out StereoDownmix downmix))
        {
            errors.Add("Choose a valid stereo fallback downmix.");
        }
        else
        {
            choices = choices with { StereoDownmix = downmix };
        }

        return choices;
    }

    private static PresetFormModel ToPresetForm(QualityPreset preset) => new()
    {
        Name = preset.Name,
        Enabled = preset.Enabled,
        ShortEdge = preset.ShortEdge,
        VideoBitrateKbps = preset.VideoBitrateKbps,
        MaxRateKbps = preset.MaxRateKbps,
        BufSizeKbps = preset.BufSizeKbps,
        AudioBitrateKbps = preset.AudioBitrateKbps,
    };

    private static QualityPreset ApplyPreset(QualityPreset preset, PresetFormModel input) => preset with
    {
        Enabled = input.Enabled,
        ShortEdge = input.ShortEdge,
        VideoBitrateKbps = input.VideoBitrateKbps,
        MaxRateKbps = input.MaxRateKbps,
        BufSizeKbps = input.BufSizeKbps,
        AudioBitrateKbps = input.AudioBitrateKbps,
    };

    private static List<AudioMode> AudioModesFrom(EncodingFormModel form)
    {
        var modes = new List<AudioMode>();
        if (form.AudioAac)
        {
            modes.Add(AudioMode.Aac);
        }

        if (form.AudioOriginal)
        {
            modes.Add(AudioMode.Original);
        }

        if (form.AudioAc3)
        {
            modes.Add(AudioMode.Ac3);
        }

        return modes;
    }

    private static bool TryParseEnum<T>(string value, out T result) where T : struct, Enum =>
        Enum.TryParse(value, out result) && Enum.IsDefined(result);

    private static long ToBytes(double gigabytes)
    {
        var bytes = Math.Round(gigabytes * AdminFormat.BytesPerGigabyte);
        return double.IsNaN(bytes) ? 0 : (long)Math.Clamp(bytes, -1d, UploadProbeCeiling);
    }
}
