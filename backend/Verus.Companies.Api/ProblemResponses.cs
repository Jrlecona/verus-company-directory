using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Verus.Companies.Domain;

namespace Verus.Companies.Api;

internal static class ProblemResponses
{
    internal static ProblemDetails Create(HttpContext context, int status,
        IDictionary<string, string[]>? errors = null)
    {
        ProblemDetails problem = errors is null ? new ProblemDetails() : new ValidationProblemDetails(errors);
        problem.Type = "about:blank";
        problem.Title = errors is null ? ReasonPhrases.GetReasonPhrase(status) : "Validation failed.";
        problem.Status = status;
        problem.Instance = context.Request.Path;
        problem.Detail = status switch
        {
            400 => "Correct the invalid request and try again.",
            404 => "The requested resource was not found.",
            >= 500 => "An unexpected error occurred.",
            _ => null
        };
        return problem;
    }

    internal static IActionResult InvalidModel(ActionContext action)
    {
        var errors = action.ModelState.Where(p => p.Value?.Errors.Count > 0)
            .GroupBy(p => p.Key.TrimStart('$', '.').ToLowerInvariant() switch
            {
                "name" => "name",
                "websiteurl" => "websiteUrl",
                "sortby" => "sortBy",
                _ => "body"
            })
            .ToDictionary(g => g.Key, g => new[] { g.Key == "body"
                ? "A valid JSON request body is required." : "Provide a valid value for this field." });
        action.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RequestValidation")
            .LogWarning("Request validation failed for {Fields}", string.Join(",", errors.Keys));
        var result = new BadRequestObjectResult(Create(action.HttpContext, 400, errors));
        result.ContentTypes.Add("application/problem+json");
        return result;
    }
}

public sealed class ProblemDetailsMiddleware(RequestDelegate next, ILogger<ProblemDetailsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (CompanyValidationException ex) when (!context.Response.HasStarted)
        {
            logger.LogWarning("Request validation failed for {Fields}", string.Join(",", ex.Errors.Keys));
            await WriteAsync(context, ProblemResponses.Create(context, 400,
                ex.Errors.ToDictionary(p => p.Key, p => p.Value.ToArray())));
            return;
        }
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            logger.LogWarning("Invalid HTTP request; status {StatusCode}", ex.StatusCode);
            await WriteAsync(context, ProblemResponses.Create(context, ex.StatusCode));
            return;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client has disconnected; do not attempt to write a response.
            return;
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            logger.LogError(ex, "Unhandled failure for {RequestPath}", context.Request.Path);
            await WriteAsync(context, ProblemResponses.Create(context, 500));
            return;
        }

        if (context.Response.StatusCode >= 400 && !context.Response.HasStarted &&
            context.Response.ContentLength is null or 0 && context.Response.ContentType is null)
            await WriteAsync(context, ProblemResponses.Create(context, context.Response.StatusCode));
    }

    private static async Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        context.Response.Clear();
        context.Response.StatusCode = problem.Status!.Value;
        // Preserve the derived ValidationProblemDetails errors dictionary when serializing.
        await context.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null,
            contentType: "application/problem+json", cancellationToken: context.RequestAborted);
    }
}
