using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using dpOnDotnet.Media;
using dpOnDotnet.Processing;
using dpOnDotnet.Projects;

namespace dpOnDotnet.Processing.Jobs;

public sealed record JobProblem(int Status, string Title, string Detail);

public static class JobProblems
{
    private const string StorageDetail = "Media storage is unavailable. Try again later.";

    public static JobProblem? Describe(Exception exception) => exception switch
    {
        JsonException => new JobProblem(400, "Invalid request", "The request body is not valid JSON."),
        ValidationException => new JobProblem(400, "Invalid request", exception.Message),
        PlanException => new JobProblem(400, "Invalid options", exception.Message),
        UnsupportedMediaException => new JobProblem(422, "Unsupported media", exception.Message),
        ConflictException => new JobProblem(409, "Conflict", exception.Message),
        PayloadTooLargeException => new JobProblem(413, "File too large", "The file is larger than the allowed limit."),
        StorageUnavailableException => new JobProblem(503, "Storage unavailable", StorageDetail),
        KeyNotFoundException => new JobProblem(404, "Not found", "The requested item was not found."),
        _ => null,
    };
}
