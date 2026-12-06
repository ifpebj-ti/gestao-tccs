using Microsoft.AspNetCore.Mvc;

namespace gestaotcc.WebApi.Config;

internal static class ApiErrors
{
    public static ProblemDetails Create(HttpContext context, int status, string detail, ILogger logger)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        context.Response.Headers["X-Correlation-Id"] = correlationId;
        context.Response.Headers.CacheControl = "no-store";
        logger.LogInformation("Resposta de erro {Status}, atendimento {CorrelationId}, requisição {RequestId}.",
            status, correlationId, context.TraceIdentifier);
        var problem = new ProblemDetails
        {
            Title = status >= 500 ? "Erro interno" : "Requisição inválida",
            Status = status,
            Detail = detail
        };
        problem.Extensions["correlationId"] = correlationId;
        return problem;
    }

    public static IActionResult InvalidModelState(ActionContext context)
    {
        var http = context.HttpContext;
        var logger = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ApiErrors));
        var problem = Create(http, StatusCodes.Status400BadRequest, "Verifique os dados enviados.", logger);
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }
}
