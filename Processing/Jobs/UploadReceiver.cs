using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;
using dpOnDotnet.Settings;

namespace dpOnDotnet.Processing.Jobs;

public sealed class UploadReceiver(IMediaStorage storage, ISettingsStore settings, JobStateWriter writer, JobRunRegistry runs,
    SourceProbe probe, IAuditLog audit)
{
    private const string SizeMismatchMessage = "The upload did not match the declared size. Upload the file again.";
    private const string InterruptedMessage = "The upload was interrupted. Upload the file again.";
    private const string DiskFullMessage = "The server ran out of disk space. Free some space, then upload the file again.";
    private const int UnixNoSpaceError = 28;
    private const int WindowsDiskFullError = 112;
    private const string CanceledMessage = "Upload was canceled.";

    public async Task<ProcessingJob> ReceiveAsync(string jobId, Stream content, string actor, CancellationToken ct)
    {
        var current = await settings.CurrentAsync(ct);
        storage.EnsureAvailable();
        var run = runs.Begin(jobId, ct);
        try
        {
            var job = await writer.RequireAsync(jobId, run.Token);
            EnsureReceivable(job, current.Settings);
            return await ReceiveRunAsync(job, content, actor, run.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return await writer.RequireAsync(jobId, ct);
        }
        finally
        {
            runs.End(jobId);
        }
    }

    private static void EnsureReceivable(ProcessingJob job, EncodingSettings settings)
    {
        if (job.State != JobState.Uploading)
        {
            throw new ConflictException("This upload was already received. Create a new upload to replace it.");
        }

        if (job.SourceBytes > settings.MaxUploadBytes)
        {
            throw new ValidationException("The file is larger than the upload limit.");
        }
    }

    private async Task<ProcessingJob> ReceiveRunAsync(ProcessingJob job, Stream content, string actor, CancellationToken token)
    {
        var partPath = storage.UploadPath(job.Id);
        try
        {
            var digest = await CopyToPartFileAsync(job, partPath, content, token);
            var uploaded = await PromoteOriginalAsync(job, partPath, digest, token);
            var inspected = await probe.InspectAsync(uploaded, token);
            await audit.WriteAsync(actor, "job.receive", job.Id, inspected.State.ToString(), inspected.Error, token);
            return inspected;
        }
        catch (OperationCanceledException)
        {
            await RollbackAsync(job.Id, partPath, JobState.Canceled, CanceledMessage, CancellationToken.None);
            throw;
        }
        catch (Exception exception) when (exception is PayloadTooLargeException or ValidationException)
        {
            await RollbackAsync(job.Id, partPath, JobState.Failed, SizeMismatchMessage, CancellationToken.None);
            throw new ValidationException(SizeMismatchMessage);
        }
        catch (IOException exception) when ((exception.HResult & 0xFFFF) is UnixNoSpaceError or WindowsDiskFullError)
        {
            await RollbackAsync(job.Id, partPath, JobState.Failed, DiskFullMessage, CancellationToken.None);
            throw new StorageUnavailableException(DiskFullMessage);
        }
        catch (StorageUnavailableException exception)
        {
            await RollbackAsync(job.Id, partPath, JobState.Failed, exception.Message, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await RollbackAsync(job.Id, partPath, JobState.Failed, InterruptedMessage, CancellationToken.None);
            throw;
        }
    }

    private static async Task<StreamDigest> CopyToPartFileAsync(ProcessingJob job, string partPath, Stream content,
        CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(partPath)!);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long bytes;
        await using (var file = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None,
            JobLimits.CopyBufferBytes, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            bytes = await StreamCopier.CopyAsync(content, file, job.SourceBytes, hash, token);
            await file.FlushAsync(token);
            file.Flush(flushToDisk: true);
        }

        if (bytes != job.SourceBytes)
        {
            throw new ValidationException(SizeMismatchMessage);
        }

        return new StreamDigest(bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    private Task<ProcessingJob> PromoteOriginalAsync(ProcessingJob job, string partPath, StreamDigest digest, CancellationToken token)
    {
        var originalPath = storage.OriginalPath(job.ProjectId, job.Id, UploadRules.ExtensionOf(job.FileName));
        Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
        File.Move(partPath, originalPath, overwrite: false);
        return writer.ChangeAsync(job, JobState.Uploaded,
            current => current with
            {
                SourcePath = originalPath,
                SourceSha256 = digest.Sha256,
                SourceBytes = digest.Bytes,
                Stage = "Uploaded",
            }, token);
    }

    private async Task RollbackAsync(string jobId, string partPath, JobState target, string message, CancellationToken ct)
    {
        File.Delete(partPath);
        var latest = await writer.RequireAsync(jobId, ct);
        if (JobTransitions.CanMove(latest.State, target))
        {
            await writer.TryChangeAsync(latest, target, job => job with { Error = message, Stage = "" }, ct);
        }
    }
}
