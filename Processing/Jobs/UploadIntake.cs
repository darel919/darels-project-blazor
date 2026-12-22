using System.ComponentModel.DataAnnotations;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class UploadIntake(IJobStore jobs, IProjectStore projects, ICategoryStore categories, ISettingsStore settings,
    IMediaStorage storage, IJobEvents events, IAuditLog audit, TimeProvider clock)
{
    public async Task<ProcessingJob> CreateAsync(NewUpload upload, string actor, CancellationToken ct)
    {
        var current = await settings.CurrentAsync(ct);
        var normalized = UploadRules.ValidateAndNormalize(upload, current.Settings);
        if (normalized.CategoryId.Length > 0)
        {
            await RequireCategoryAsync(normalized.CategoryId, ct);
        }

        EnsureCapacity(normalized.Size);
        var project = await ResolveProjectAsync(normalized, ct);
        var now = clock.GetUtcNow();
        var job = new ProcessingJob
        {
            Id = Guid.NewGuid().ToString("N"),
            ProjectId = project.Id,
            Owner = actor,
            FileName = normalized.FileName,
            State = JobState.Uploading,
            Stage = "Waiting for file",
            SourceBytes = normalized.Size,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var created = await jobs.CreateAsync(job, ct);
        await audit.WriteAsync(actor, "job.create", created.Id, "ok", $"project {project.Id}", ct);
        events.Publish(created);
        return created;
    }

    public async Task UpdateDetailsAsync(string jobId, UploadDetails details, string actor, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct) ?? throw new KeyNotFoundException("The job was not found.");
        if (job.State is not (JobState.Uploading or JobState.Uploaded or JobState.Probing or JobState.AwaitingOptions))
        {
            throw new ConflictException("Details can only be changed here before processing starts.");
        }

        var normalized = UploadRules.NormalizeDetails(details);
        await RequireCategoryAsync(normalized.CategoryId, ct);
        var existing = await projects.FindAsync(job.ProjectId, ct)
            ?? throw new KeyNotFoundException("The project was not found.");
        await SaveDetailsAsync(existing, normalized, ct);
        await audit.WriteAsync(actor, "job.details", jobId, "ok", $"project {existing.Id}", ct);
    }

    private async Task RequireCategoryAsync(string categoryId, CancellationToken ct)
    {
        if (await categories.FindAsync(categoryId, ct) is null)
        {
            throw new ValidationException("Choose an existing category.");
        }
    }

    private void EnsureCapacity(long size)
    {
        storage.EnsureAvailable();
        if (storage.Check().FreeBytes < size * 2)
        {
            throw new StorageUnavailableException("There is not enough free disk space for this upload.");
        }
    }

    private async Task<Project> ResolveProjectAsync(NewUpload upload, CancellationToken ct) =>
        upload.ProjectId is null
            ? await CreateDraftAsync(upload, ct)
            : await UpdateExistingAsync(upload, ct);

    private async Task<Project> CreateDraftAsync(NewUpload upload, CancellationToken ct)
    {
        var draft = new Project
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = upload.Title,
            Description = upload.Description,
            Creator = upload.Creator,
            IsHidden = true,
            UploadStatus = "draft",
            CategoryIds = upload.CategoryId.Length > 0 ? [upload.CategoryId] : [],
            CreatedAt = upload.RecordedAt,
            UpdatedAt = clock.GetUtcNow(),
        };
        return await projects.CreateAsync(draft, ct);
    }

    private async Task<Project> UpdateExistingAsync(NewUpload upload, CancellationToken ct)
    {
        var existing = await projects.FindAsync(upload.ProjectId!, ct)
            ?? throw new KeyNotFoundException("The project was not found.");
        var details = new UploadDetails(upload.Title, upload.Description, upload.CategoryId, upload.Creator, upload.RecordedAt);
        return await SaveDetailsAsync(existing, details, ct);
    }

    private async Task<Project> SaveDetailsAsync(Project existing, UploadDetails details, CancellationToken ct)
    {
        if (existing.ArchivedAt is not null)
        {
            throw new ConflictException("The project is archived.");
        }

        var updated = existing with
        {
            Title = details.Title,
            Description = details.Description,
            Creator = details.Creator,
            CategoryIds = details.CategoryId.Length > 0 ? [details.CategoryId] : existing.CategoryIds,
            CreatedAt = details.RecordedAt,
            UpdatedAt = clock.GetUtcNow(),
        };
        return await projects.UpdateAsync(updated, ct);
    }
}
