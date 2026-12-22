using dpOnDotnet.Media;

namespace dpOnDotnet.Processing.Jobs;

public sealed class JobArtifacts(IMediaStorage storage)
{
    public string StagingPath(string jobId) => storage.StagingDirectory(jobId);

    public void DeleteStaging(string jobId)
    {
        var path = storage.StagingDirectory(jobId);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    public void DeleteUploadPart(string jobId)
    {
        var path = storage.UploadPath(jobId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
