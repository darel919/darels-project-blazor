using dpOnDotnet.Components.Admin.Capabilities;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Components.Admin.EncodingConfig;

public enum EncodingOutcomeKind { Invalid, NoChange, Review, Saved, Conflict }

public sealed record EncodingReview(IReadOnlyList<SettingChange> Changes, IReadOnlyList<SamplePreview> Previews, string Digest, string? CapabilityFailure);

public sealed record EncodingOutcome(EncodingOutcomeKind Kind, string Message, IReadOnlyList<string> Errors, EncodingReview? Review, VersionedSettings? Saved);

public sealed class EncodingSubmission(ISettingsStore store, IEncodePlanner planner)
{
    public const int HistoryLimit = 50;

    private const string ConflictMessage =
        "Settings changed in another session. Reload this page to see the latest version, then apply your edits again.";

    public async Task<EncodingOutcome> ReviewOrSaveAsync(EncodingFormModel form, CapabilityProbeResult probe, string actor, CancellationToken ct)
    {
        var current = await store.CurrentAsync(ct);
        if (form.Version != current.Version)
        {
            return Conflict();
        }

        var draft = EncodingFormMapper.ToDraft(form, current.Settings);
        var errors = draft.Errors.Concat(EncodingCapabilityGate.Blockers(draft.Settings, probe.Capabilities)).ToList();
        if (errors.Count > 0)
        {
            return Invalid("Fix these problems before reviewing the changes.", errors);
        }

        var changes = EncodingChanges.Between(current.Settings, draft.Settings);
        if (changes.Count == 0)
        {
            return new EncodingOutcome(EncodingOutcomeKind.NoChange, "No changes to save.", [], null, null);
        }

        var digest = EncodingChanges.Digest(draft.Settings);
        if (form.ReviewDigest != digest || !form.ConfirmChanges)
        {
            return Review(draft.Settings, changes, digest, probe);
        }

        return await SaveAsync(draft.Settings, form.Version, actor, ct);
    }

    public async Task<EncodingOutcome> RollbackAsync(RollbackRequest request, CapabilityProbeResult probe, string actor, CancellationToken ct)
    {
        var current = await store.CurrentAsync(ct);
        if (request.ExpectedVersion != current.Version)
        {
            return Conflict();
        }

        if (!request.Confirm)
        {
            return Invalid("Confirm the rollback before restoring a version.", []);
        }

        var history = await store.HistoryAsync(HistoryLimit, ct);
        var target = history.FirstOrDefault(entry => entry.Version == request.Version);
        if (target is null)
        {
            return Invalid("That version is not in the recent history.", []);
        }

        var errors = SettingsValidator.Validate(target.Settings)
            .Concat(EncodingCapabilityGate.Blockers(target.Settings, probe.Capabilities))
            .ToList();
        if (errors.Count > 0)
        {
            return Invalid($"Version {target.Version} cannot be restored.", errors);
        }

        return await RestoreAsync(target, request.ExpectedVersion, actor, ct);
    }

    private EncodingOutcome Review(EncodingSettings draft, IReadOnlyList<SettingChange> changes, string digest, CapabilityProbeResult probe)
    {
        var previews = EncodingPreview.Build(planner, draft, probe.Capabilities);
        var review = new EncodingReview(changes, previews, digest, probe.Failure);
        return new EncodingOutcome(EncodingOutcomeKind.Review, "Review the changes before saving.", [], review, null);
    }

    private async Task<EncodingOutcome> SaveAsync(EncodingSettings draft, int expectedVersion, string actor, CancellationToken ct)
    {
        try
        {
            var saved = await store.SaveAsync(draft, expectedVersion, actor, ct);
            return Saved($"Saved as version {saved.Version}. New uploads use these settings; existing jobs keep their snapshot.", saved);
        }
        catch (ConflictException)
        {
            return Conflict();
        }
    }

    private async Task<EncodingOutcome> RestoreAsync(VersionedSettings target, int expectedVersion, string actor, CancellationToken ct)
    {
        try
        {
            var restored = await store.RollbackAsync(target.Version, expectedVersion, actor, ct);
            return Saved($"Version {target.Version} restored as version {restored.Version}.", restored);
        }
        catch (ConflictException)
        {
            return Conflict();
        }
    }

    private static EncodingOutcome Saved(string message, VersionedSettings saved) =>
        new(EncodingOutcomeKind.Saved, message, [], null, saved);

    private static EncodingOutcome Invalid(string message, IReadOnlyList<string> errors) =>
        new(EncodingOutcomeKind.Invalid, message, errors, null, null);

    private static EncodingOutcome Conflict() =>
        new(EncodingOutcomeKind.Conflict, ConflictMessage, [], null, null);
}
