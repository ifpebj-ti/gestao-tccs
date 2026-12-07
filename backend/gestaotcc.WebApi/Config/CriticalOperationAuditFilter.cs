using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using gestaotcc.Application.UseCases;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace gestaotcc.WebApi.Config;

/// <summary>
/// Audita operações de escrita nos fluxos de TCC e assinatura sem registrar dados do corpo.
/// </summary>
public sealed class CriticalOperationAuditFilter(IAuditLogger auditLogger) : IAsyncActionFilter
{
    private static readonly HashSet<string> AuditedControllers = ["TccController", "SignatureController"];
    private static readonly HashSet<string> TargetIdProperties = ["TccId", "IdTcc", "DocumentId", "ProposalId"];

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var controllerName = context.Controller.GetType().Name;
        if (!AuditedControllers.Contains(controllerName) || HttpMethods.IsGet(context.HttpContext.Request.Method) ||
            HttpMethods.IsHead(context.HttpContext.Request.Method) || HttpMethods.IsOptions(context.HttpContext.Request.Method))
        {
            await next();
            return;
        }

        ActionExecutedContext executed;
        try
        {
            executed = await next();
        }
        catch
        {
            await WriteAuditAsync(context, controllerName, "FAILURE");
            throw;
        }

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            await WriteAuditAsync(context, controllerName, "FAILURE");
            return;
        }

        var statusCode = (executed.Result as IStatusCodeActionResult)?.StatusCode
            ?? context.HttpContext.Response.StatusCode;
        var result = statusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden
            ? "DENIED"
            : statusCode >= 400 ? "FAILURE" : "SUCCESS";

        await WriteAuditAsync(context, controllerName, result);
    }

    private Task WriteAuditAsync(ActionExecutingContext context, string controllerName, string result)
    {
        var userId = context.HttpContext.User.FindFirst("userId")?.Value;
        var actorId = long.TryParse(userId, out var parsedUserId) && parsedUserId > 0
            ? parsedUserId.ToString(CultureInfo.InvariantCulture)
            : "anonymous";
        var actionName = context.ActionDescriptor.RouteValues.TryGetValue("action", out var routeActionName)
            ? routeActionName ?? "unknown"
            : "unknown";
        var action = $"{controllerName.Replace("Controller", "", StringComparison.Ordinal).ToUpperInvariant()}_{ToAuditAction(actionName)}";
        var correlationId = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier;

        return auditLogger.LogEventAsync(new AuditEventData(
            action,
            actorId,
            GetSafeTargetId(context),
            result,
            correlationId));
    }

    private static string GetSafeTargetId(ActionExecutingContext context)
    {
        var identifiers = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var routeKey in new[] { "tccId", "documentId", "id" })
        {
            if (context.RouteData.Values.TryGetValue(routeKey, out var routeValue) &&
                long.TryParse(routeValue?.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0)
                identifiers[routeKey] = id;
        }

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            foreach (var propertyName in TargetIdProperties)
            {
                var property = argument.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
                if (property?.PropertyType != typeof(long)) continue;
                if (property.GetValue(argument) is long id && id > 0)
                    identifiers[propertyName] = id;
            }
        }

        var targetId = string.Join(';', identifiers.Select(pair => $"{pair.Key}:{pair.Value.ToString(CultureInfo.InvariantCulture)}"));
        return string.IsNullOrEmpty(targetId) ? "unresolved" : targetId.Length <= 100 ? targetId : targetId[..100];
    }

    private static string ToAuditAction(string actionName)
    {
        var result = new System.Text.StringBuilder(actionName.Length + 8);
        for (var index = 0; index < actionName.Length; index++)
        {
            var character = actionName[index];
            if (char.IsUpper(character) && index > 0) result.Append('_');
            result.Append(char.ToUpperInvariant(character));
        }
        return result.ToString();
    }
}
