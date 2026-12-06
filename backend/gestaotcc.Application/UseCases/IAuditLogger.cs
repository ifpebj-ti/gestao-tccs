using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace gestaotcc.Application.UseCases;

public sealed record AuditUserSecurityState(IReadOnlyList<string> Profiles, string Status, long? CampiCourseId);
public sealed record AuditCatalogState(string Name, string? City = null, string? Level = null, long? CampiId = null);
public sealed record AuditActor(string Id, string CorrelationId);

public sealed record AuditEventData(
    string Action,
    string ActorId,
    string TargetId,
    string Result,
    string CorrelationId,
    AuditUserSecurityState? PreviousState = null,
    AuditUserSecurityState? NewState = null,
    AuditCatalogState? PreviousCatalogState = null,
    AuditCatalogState? NewCatalogState = null);

public interface IAuditLogger
{
    Task LogEventAsync(AuditEventData auditEvent, CancellationToken cancellationToken = default);
}
