using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using dpOnDotnet.Auth;
using dpOnDotnet.Processing;
using Microsoft.AspNetCore.Http.Features;

namespace dpOnDotnet.Processing.Jobs;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization(Policies.Author).AddEndpointFilter(JobFilters.MapProblemsAsync);
        api.MapPost("/uploads", CreateUploadAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
        api.MapPut("/uploads/{jobId}/content", ReceiveContentAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
        api.MapPut("/jobs/{id}/details", UpdateDetailsAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
        api.MapGet("/jobs/events", StreamEvents);
        api.MapGet("/jobs/{id}", GetJobAsync);
        api.MapGet("/jobs/{id}/options", GetOptionsAsync);
        api.MapPost("/jobs/{id}/choices", SubmitChoicesAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
        api.MapPost("/jobs/{id}/cancel", CancelAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
        api.MapPost("/jobs/{id}/retry", RetryAsync).AddEndpointFilter(JobFilters.RequireAntiforgeryAsync);
    }

    private static async Task<IResult> CreateUploadAsync(HttpContext http, IJobService jobs, CancellationToken ct)
    {
        var request = await http.Request.ReadFromJsonAsync<CreateUploadRequest>(JobJson.Options, ct)
            ?? throw new ValidationException("A request body is required.");
        var upload = new NewUpload(request.ProjectId, request.Title, request.Description, request.CategoryId, request.Creator,
            request.RecordedAt, request.FileName, request.Size);
        var job = await jobs.CreateUploadAsync(upload, http.User.Actor(), ct);
        return TypedResults.Json(new CreatedUploadDto(job.Id, job.ProjectId), JobJson.Options,
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> ReceiveContentAsync(string jobId, HttpContext http, IJobService jobs, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = null;
        }

        var job = await jobs.ReceiveAsync(jobId, http.Request.Body, http.User.Actor(), ct);
        return TypedResults.Json(JobDto.From(job), JobJson.Options);
    }

    private static async Task<IResult> UpdateDetailsAsync(string id, HttpContext http, IJobService jobs, CancellationToken ct)
    {
        var details = await http.Request.ReadFromJsonAsync<UploadDetails>(JobJson.Options, ct)
            ?? throw new ValidationException("Details are required.");
        await jobs.UpdateDetailsAsync(id, details, http.User.Actor(), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetJobAsync(string id, JobQueries queries, CancellationToken ct) =>
        TypedResults.Json(await queries.GetAsync(id, ct), JobJson.Options);

    private static async Task<IResult> GetOptionsAsync(string id, JobQueries queries, CancellationToken ct) =>
        TypedResults.Json(await queries.GetOptionsAsync(id, ct), JobJson.Options);

    private static async Task<IResult> SubmitChoicesAsync(string id, HttpContext http, IJobService jobs, CancellationToken ct)
    {
        var choices = await http.Request.ReadFromJsonAsync<EncodeChoices>(JobJson.Options, ct)
            ?? throw new ValidationException("Encoding choices are required.");
        var job = await jobs.SubmitAsync(id, choices, http.User.Actor(), ct);
        return TypedResults.Json(JobDto.From(job), JobJson.Options);
    }

    private static async Task<IResult> CancelAsync(string id, HttpContext http, IJobService jobs, CancellationToken ct)
    {
        await jobs.CancelAsync(id, http.User.Actor(), ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RetryAsync(string id, HttpContext http, IJobService jobs, CancellationToken ct)
    {
        await jobs.RetryAsync(id, http.User.Actor(), ct);
        return TypedResults.NoContent();
    }

    private static IResult StreamEvents(IJobEvents events, CancellationToken ct) =>
        TypedResults.ServerSentEvents(ProjectEventsAsync(events, ct));

    private static async IAsyncEnumerable<JobDto> ProjectEventsAsync(IJobEvents events,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var job in events.SubscribeAsync(ct))
        {
            yield return JobDto.From(job);
        }
    }
}
