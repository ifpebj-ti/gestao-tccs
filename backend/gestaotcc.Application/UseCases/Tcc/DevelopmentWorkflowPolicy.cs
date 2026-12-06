using gestaotcc.Domain.Entities.Document;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Enums;

namespace gestaotcc.Application.UseCases.Tcc;

internal static class DevelopmentWorkflowPolicy
{
    public static bool CanAdvance(TccEntity tcc, IEnumerable<DocumentTypeEntity> documentTypes)
    {
        if (tcc.Status != nameof(StatusTccType.IN_PROGRESS) ||
            tcc.Step != nameof(StepTccType.DEVELOPMENT_AND_MONITORING) ||
            tcc.AdvisorChanges.Any(change => change.Status is "PENDING_SIGNATURES" or "PENDING_COORDINATION"))
            return false;

        var requiredTypes = documentTypes.Where(type => type.SignatureOrder == 3 && !IsAdvisorChangeDocumentType(type.Name)).ToList();
        var documentsByType = tcc.Documents.ToLookup(document => document.DocumentTypeId);
        return requiredTypes.Count > 0 && requiredTypes.All(type =>
            documentsByType.Contains(type.Id) && documentsByType[type.Id].All(document => IsSigned(tcc, document, type)));
    }

    public static bool IsAdvisorChangeDocumentType(string? name) =>
        name?.Contains("ANEXO V -", StringComparison.OrdinalIgnoreCase) == true ||
        name?.Contains("ANEXO IX", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsSigned(TccEntity tcc, DocumentEntity document, DocumentTypeEntity type)
    {
        if (!Enum.TryParse<MethoSignatureType>(type.MethodSignature, out var method) ||
            method is not (MethoSignatureType.ONLY_DOCS or MethoSignatureType.NOT_ONLY_DOCS)) return false;

        var roles = type.Profiles.Select(profile => profile.Role).ToHashSet();
        var expected = tcc.UserTccs.Where(member => roles.Contains(member.Profile.Role) &&
            (method == MethoSignatureType.ONLY_DOCS
                ? document.UserId is null || member.UserId == document.UserId
                : member.Profile.Role != "STUDENT" || member.UserId == document.UserId))
            .Select(member => member.UserId).ToHashSet();
        return expected.Count > 0 && expected.IsSubsetOf(document.Signatures.Select(signature => signature.UserId));
    }
}
