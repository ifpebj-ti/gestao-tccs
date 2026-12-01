using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace gestaotcc.Application.UseCases;

public sealed record AuditUserSecurityState(IReadOnlyList<string> Profiles, string Status, long? CampiCourseId);

public sealed record AuditEventData(
    string Action,
    string ActorId,
    string TargetId,
    string Result,
    string CorrelationId,
    AuditUserSecurityState? PreviousState = null,
    AuditUserSecurityState? NewState = null);

public interface IAuditLogger
{
    Task LogEventAsync(AuditEventData auditEvent, CancellationToken cancellationToken = default);
}
