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
            PreviousStateJson = SerializeState((object?)auditEvent.PreviousState ?? auditEvent.PreviousCatalogState),
            NewStateJson = SerializeState((object?)auditEvent.NewState ?? auditEvent.NewCatalogState)
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string? SerializeState(object? state) =>
        state is null ? null : JsonSerializer.Serialize(state, JsonOptions);
}
