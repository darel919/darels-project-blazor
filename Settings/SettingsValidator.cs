namespace dpOnDotnet.Settings;

public static class SettingsValidator
{
    public static IReadOnlyList<string> Validate(EncodingSettings settings)
    {
        var errors = new List<string>();
        var presets = settings.Presets;
        if (!presets.Any(preset => preset.Enabled))
        {
            errors.Add("Enable at least one quality preset.");
        }

        if (presets.Select(preset => preset.Name).Distinct().Count() != presets.Count)
        {
            errors.Add("Preset names must be unique.");
        }

        errors.AddRange(presets.SelectMany(ValidatePreset));
        if (!presets.Any(preset => preset.Enabled && preset.ShortEdge <= settings.DefaultMaxShortEdge))
        {
            errors.Add("The default maximum must be at or above an enabled preset.");
        }

        if (settings.AudioModes.Count == 0 || !settings.AudioModes.Contains(settings.DefaultAudioMode))
        {
            errors.Add("The default audio mode must be one of the enabled audio modes.");
        }

        if (!Enum.IsDefined(settings.StereoDownmix))
        {
            errors.Add("Choose a valid stereo fallback downmix.");
        }

        if (!Enum.IsDefined(settings.EncoderFallback))
        {
            errors.Add("Choose a valid encoder fallback.");
        }

        AddRange(errors, settings.SegmentSeconds, 2, 10, "Segment length (seconds)");
        AddRange(errors, settings.ConcurrentJobs, 1, 8, "Concurrent jobs");
        AddRange(errors, settings.FfmpegThreads, 0, 64, "FFmpeg threads");
        AddRange(errors, settings.JobTimeoutMinutes, 5, 10080, "Job timeout (minutes)");
        AddRange(errors, settings.StagingRetentionHours, 1, 720, "Staging retention (hours)");
        AddRange(errors, settings.MaxUploadBytes, 1L << 20, 1L << 40, "Maximum upload bytes");
        AddRange(errors, settings.LoudnessTargetLufs, -36, -9, "Loudness target (LUFS)");
        return errors;
    }

    private static IEnumerable<string> ValidatePreset(QualityPreset preset)
    {
        if (preset.ShortEdge is < 144 or > 4320 || preset.ShortEdge % 2 != 0)
        {
            yield return $"{preset.Name}: short edge must be an even number between 144 and 4320.";
        }

        if (preset.VideoBitrateKbps is < 100 or > 100_000 || preset.MaxRateKbps < preset.VideoBitrateKbps || preset.MaxRateKbps > 120_000)
        {
            yield return $"{preset.Name}: bitrate must be 100-100000 kbps and maxrate at least the bitrate.";
        }

        if (preset.BufSizeKbps < preset.MaxRateKbps || preset.BufSizeKbps > 240_000)
        {
            yield return $"{preset.Name}: buffer size must be at least the maxrate.";
        }

        if (preset.AudioBitrateKbps is < 64 or > 640)
        {
            yield return $"{preset.Name}: audio bitrate must be 64-640 kbps.";
        }
    }

    private static void AddRange(List<string> errors, double value, double min, double max, string label)
    {
        if (value < min || value > max)
        {
            errors.Add($"{label} must be between {min} and {max}.");
        }
    }
}
