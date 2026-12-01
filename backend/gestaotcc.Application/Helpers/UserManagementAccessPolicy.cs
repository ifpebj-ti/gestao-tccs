using gestaotcc.Domain.Entities.User;

namespace gestaotcc.Application.Helpers;

public static class UserManagementAccessPolicy
{
    private static readonly HashSet<string> ElevatedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "ADMIN", "COORDINATOR", "SUPERVISOR"
    };

    public static bool CanCreate(
        long requesterId,
        IEnumerable<string> requesterRoles,
        long? requesterCampiCourseId,
        long targetCampiCourseId,
        IEnumerable<string> requestedProfiles)
    {
        if (requesterId <= 0) return false;

        var roles = Normalize(requesterRoles);
        var requested = NormalizeExpandedProfiles(requestedProfiles);
        var isAdmin = roles.Contains("ADMIN");
        var canManageUsers = isAdmin || roles.Contains("COORDINATOR") || roles.Contains("SUPERVISOR");
        if (!canManageUsers || requested.Count == 0 || requested.Contains("ADMIN")) return false;

        if (!isAdmin)
        {
            if (!HasValidScope(requesterCampiCourseId, targetCampiCourseId)) return false;
            if (requested.Overlaps(ElevatedRoles)) return false;
        }

        return true;
    }

    public static bool CanUpdate(
        long requesterId,
        IEnumerable<string> requesterRoles,
        long? requesterCampiCourseId,
        UserEntity target,
        long targetCampiCourseId,
        IEnumerable<string> requestedProfiles,
        string requestedStatus)
    {
        if (requesterId <= 0 || target is null || target.Id <= 0) return false;

        var roles = Normalize(requesterRoles);
        var currentProfiles = NormalizeExpandedProfiles(target.Profile?.Select(profile => profile.Role));
        var requested = NormalizeExpandedProfiles(requestedProfiles);
        var isAdmin = roles.Contains("ADMIN");
        var canManageUsers = isAdmin || roles.Contains("COORDINATOR") || roles.Contains("SUPERVISOR");
        if (!canManageUsers || requested.Count == 0) return false;

        var targetIsAdmin = currentProfiles.Contains("ADMIN");
        var requestedIsAdmin = requested.Contains("ADMIN");

        // The regular user-management flow must neither grant nor remove ADMIN.
        if (targetIsAdmin != requestedIsAdmin) return false;
        if (targetIsAdmin && !isAdmin) return false;

        if (requesterId == target.Id &&
            (!currentProfiles.SetEquals(requested) ||
             !string.Equals(target.Status, requestedStatus, StringComparison.OrdinalIgnoreCase) ||
             target.CampiCourseId != targetCampiCourseId))
            return false;

        if (!isAdmin)
        {
            if (targetIsAdmin || (requesterId != target.Id && requested.Overlaps(ElevatedRoles))) return false;
            if (!HasValidScope(requesterCampiCourseId, target.CampiCourseId) ||
                !HasValidScope(requesterCampiCourseId, targetCampiCourseId)) return false;

            // Only an administrator may activate or deactivate an account.
            if (!string.Equals(target.Status, requestedStatus, StringComparison.OrdinalIgnoreCase)) return false;
        }

        return true;
    }

    private static HashSet<string> NormalizeExpandedProfiles(IEnumerable<string>? roles) =>
        Normalize(ProfileHelper.ExpandProfiles((roles ?? Enumerable.Empty<string>()).ToList()));

    private static HashSet<string> Normalize(IEnumerable<string>? roles) =>
        (roles ?? Enumerable.Empty<string>())
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Select(role => role.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool HasValidScope(long? requesterCampiCourseId, long? targetCampiCourseId) =>
        requesterCampiCourseId is > 0 && targetCampiCourseId > 0 && requesterCampiCourseId == targetCampiCourseId;
}
