using System.Security.Claims;
using gestaotcc.Application.UseCases;
using gestaotcc.WebApi.Config;
using gestaotcc.WebApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using NSubstitute;

namespace gestaotcc.Test.Integration;

public class CriticalOperationAuditFilterTests
{
    [Fact]
    public async Task SignatureWrite_LogsActorTargetResultAndCorrelationWithoutBodyData()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        auditLogger.LogEventAsync(Arg.Any<AuditEventData>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var filter = new CriticalOperationAuditFilter(auditLogger);
        var input = new SignatureInput { TccId = 17, DocumentId = 29, Email = "private@example.test" };
        var (context, controller) = CreateContext(new SignatureController(null!), "SignSignature", "POST", input, 42);

        await filter.OnActionExecutionAsync(context, () => Task.FromResult(new ActionExecutedContext(
            context,
            new List<IFilterMetadata>(),
            controller)
        {
            Result = new OkResult()
        }));

        await auditLogger.Received(1).LogEventAsync(Arg.Is<AuditEventData>(audit =>
            audit.Action == "SIGNATURE_SIGN_SIGNATURE" &&
            audit.ActorId == "42" &&
            audit.TargetId.Contains("17") && audit.TargetId.Contains("29") &&
            !audit.TargetId.Contains("private@example.test") &&
            audit.Result == "SUCCESS" &&
            audit.CorrelationId == "trace-test-1"), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(403, "DENIED")]
    [InlineData(422, "FAILURE")]
    public async Task TccWrite_ClassifiesHttpFailures(int statusCode, string expectedResult)
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        auditLogger.LogEventAsync(Arg.Any<AuditEventData>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var filter = new CriticalOperationAuditFilter(auditLogger);
        var (context, controller) = CreateContext(new TccController(), "AdvanceDevelopment", "POST", null, 42);

        await filter.OnActionExecutionAsync(context, () => Task.FromResult(new ActionExecutedContext(
            context,
            new List<IFilterMetadata>(),
            controller)
        {
            Result = new StatusCodeResult(statusCode)
        }));

        await auditLogger.Received(1).LogEventAsync(Arg.Is<AuditEventData>(audit =>
            audit.Action == "TCC_ADVANCE_DEVELOPMENT" && audit.ActorId == "42" && audit.Result == expectedResult),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadRequest_IsNotAuditedByTheWriteFilter()
    {
        var auditLogger = Substitute.For<IAuditLogger>();
        var filter = new CriticalOperationAuditFilter(auditLogger);
        var (context, controller) = CreateContext(new TccController(), "FindTcc", "GET", null, 42);

        await filter.OnActionExecutionAsync(context, () => Task.FromResult(new ActionExecutedContext(
            context,
            new List<IFilterMetadata>(),
            controller)
        {
            Result = new OkResult()
        }));

        await auditLogger.DidNotReceive().LogEventAsync(Arg.Any<AuditEventData>(), Arg.Any<CancellationToken>());
    }

    private static (ActionExecutingContext Context, object Controller) CreateContext(
        ControllerBase controller, string action, string method, object? argument, long actorId)
    {
        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = "trace-test-1",
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("userId", actorId.ToString())], "test"))
        };
        httpContext.Request.Method = method;
        var routeData = new RouteData();
        routeData.Values["tccId"] = "17";
        routeData.Values["documentId"] = "29";
        var descriptor = new ActionDescriptor
        {
            RouteValues = new Dictionary<string, string?> { ["action"] = action }
        };
        var actionContext = new ActionContext(httpContext, routeData, descriptor);
        var arguments = new Dictionary<string, object?>();
        if (argument is not null) arguments["data"] = argument;
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments, controller);
        return (context, controller);
    }

    private sealed class SignatureInput
    {
        public long TccId { get; init; }
        public long DocumentId { get; init; }
        public string Email { get; init; } = string.Empty;
    }
}
