using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;

namespace gestaotcc.Application.UseCases.Tcc;

internal static class ProposalAdvisorPolicy
{
    public static ProfileEntity? EligibleProfile(UserEntity advisor, long? campiCourseId) =>
        campiCourseId is > 0 && advisor.CampiCourseId == campiCourseId && advisor.Status == "ACTIVE"
            ? advisor.Profile.FirstOrDefault(profile => profile.Role == "ADVISOR")
            : null;

    public static bool CanDecide(TccEntity tcc, long userId) =>
        TccAdvisorAuthorization.IsAdvisorOf(tcc, userId) &&
        !tcc.UserTccs.Any(member => member.UserId == userId && member.Profile.Role == "STUDENT") &&
        !tcc.ParticipantInvitations.Any(invitation => invitation.UserId == userId);

    public static bool CanBeAssigned(TccEntity tcc, UserEntity advisor, IEnumerable<UserTccEntity> students) =>
        !students.Any(member => member.UserId == advisor.Id || member.User.CampiCourseId != advisor.CampiCourseId) &&
        !tcc.ParticipantInvitations.Any(invitation => invitation.UserId == advisor.Id ||
            string.Equals(invitation.Email.Trim(), advisor.Email.Trim(), StringComparison.OrdinalIgnoreCase));
}
