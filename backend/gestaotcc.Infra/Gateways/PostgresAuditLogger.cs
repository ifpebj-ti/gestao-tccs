using System.Text.Json;
using gestaotcc.Application.UseCases;
using gestaotcc.Domain.Entities;
using gestaotcc.Infra.Database;

namespace gestaotcc.Infra.Gateways;

public sealed class PostgresAuditLogger(AppDbContext dbContext) : IAuditLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task LogEventAsync(AuditEventData auditEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        dbContext.AuditEvents.Add(new AuditEventEntity
        {
            ActorId = auditEvent.ActorId,
            Action = auditEvent.Action,
            TargetId = auditEvent.TargetId,
            Result = auditEvent.Result,
            CorrelationId = auditEvent.CorrelationId,
            OccurredAt = DateTimeOffset.UtcNow,
            PreviousStateJson = auditEvent.PreviousState is null ? null : JsonSerializer.Serialize(auditEvent.PreviousState, JsonOptions),
            NewStateJson = auditEvent.NewState is null ? null : JsonSerializer.Serialize(auditEvent.NewState, JsonOptions)
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
