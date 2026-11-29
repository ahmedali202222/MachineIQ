using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MachineIQ.Api.Services;

/// <summary>Turns a broken floor rule into a 400 with the same shape as ASP.NET's own validation errors.</summary>
public class FloorRuleExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not FloorRuleException rule) return false;

        http.Response.StatusCode = StatusCodes.Status400BadRequest;
        var details = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            [rule.Field] = [rule.Message],
        })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "That doesn't match the floor.",
        };
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = details,
            Exception = exception,
        });
    }
}
