using gestaotcc.Domain.Entities.Tcc;

namespace gestaotcc.Application.UseCases.Tcc;

public static class TccApprovalPolicy
{
    public static bool IsAuthor(TccEntity tcc, long userId) =>
        tcc.UserTccs.Any(member => member.UserId == userId && member.Profile?.Role == "STUDENT");

    public static bool HasIncompatibleSignatureRoles(TccEntity tcc, long userId)
    {
        var roles = tcc.UserTccs
            .Where(member => member.UserId == userId)
            .Select(member => member.Profile?.Role)
            .Where(role => role is "STUDENT" or "ADVISOR" or "COORDINATOR" or "SUPERVISOR" or "BANKING")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return roles.Length > 1;
    }

    public static bool HasIncompatibleSignatureRoles(TccEntity tcc) =>
        tcc.UserTccs.GroupBy(member => member.UserId)
            .Any(group => HasIncompatibleSignatureRoles(tcc, group.Key));
}
