using gestaotcc.Domain.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace gestaotcc.WebApi.Config;

internal sealed class PublicErrorResultFilter(ILogger<PublicErrorResultFilter> logger) : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult { Value: FormatDetails error } result || error.Status is not (>= 400 and <= 599)) return;
        var status = result.StatusCode ?? error.Status.Value;
        var detail = status >= 500 ? "Não foi possível concluir a operação. Informe o identificador de atendimento." : error.Detail;
        var problem = ApiErrors.Create(context.HttpContext, status, detail, logger);
        context.Result = new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
