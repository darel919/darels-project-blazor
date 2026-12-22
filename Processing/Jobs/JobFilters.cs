using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace dpOnDotnet.Processing.Jobs;

public static class JobFilters
{
    public static async ValueTask<object?> RequireAntiforgeryAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Problem(title: "Invalid request", detail: "The anti-forgery token is missing or invalid.", statusCode: 400);
        }

        return await next(context);
    }

    public static async ValueTask<object?> MapProblemsAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (Exception exception) when (JobProblems.Describe(exception) is not null)
        {
            var problem = JobProblems.Describe(exception)!;
            return Results.Problem(title: problem.Title, detail: problem.Detail, statusCode: problem.Status);
        }
    }
}
