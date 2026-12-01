using System.Text.Json;
using gestaotcc.Application.UseCases;
using gestaotcc.Domain.Entities;
using gestaotcc.Infra.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace gestaotcc.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "ADMIN")]
public sealed class AuditController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEventResponse>>> GetEvents(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1 || pageSize is < 1 or > 100)
            return BadRequest("pageNumber deve ser positivo e pageSize deve estar entre 1 e 100.");

        var events = await dbContext.AuditEvents.AsNoTracking()
            .OrderByDescending(item => item.OccurredAt)
            .ThenByDescending(item => item.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(events.Select(ToResponse).ToList());
    }

    private static AuditEventResponse ToResponse(AuditEventEntity item) => new(
        item.Id,
        item.ActorId,
        item.Action,
        item.TargetId,
        item.Result,
        item.OccurredAt,
        item.CorrelationId,
        Deserialize(item.PreviousStateJson),
        Deserialize(item.NewStateJson));

    private static AuditUserSecurityState? Deserialize(string? value) => value is null
        ? null
        : JsonSerializer.Deserialize<AuditUserSecurityState>(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public sealed record AuditEventResponse(long Id, string ActorId, string Action, string TargetId, string Result,
        DateTimeOffset OccurredAt, string CorrelationId, AuditUserSecurityState? PreviousState,
        AuditUserSecurityState? NewState);
}
