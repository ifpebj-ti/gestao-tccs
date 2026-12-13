using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.User;
using Xunit;

namespace gestaotcc.Test.UseCases.User;

public class UserManagementAccessPolicyTests
{
    [Fact]
    public void AdminCannotCreateAnotherAdminThroughUserManagement()
    {
        Assert.False(UserManagementAccessPolicy.CanCreate(
            1, ["ADMIN"], null, 99, ["ADMIN"]));
    }

    [Theory]
    [InlineData("COORDINATOR")]
    [InlineData("SUPERVISOR")]
    public void ScopedManagerCannotCreateElevatedRoles(string requesterRole)
    {
        Assert.False(UserManagementAccessPolicy.CanCreate(
            1, [requesterRole], 22, 22, ["ADVISOR", "SUPERVISOR"]));
    }

    [Fact]
    public void CanCreateRejectsInvalidRequesterRoleAndEmptyProfiles()
    {
        Assert.False(UserManagementAccessPolicy.CanCreate(0, ["ADMIN"], null, 22, ["STUDENT"]));
        Assert.False(UserManagementAccessPolicy.CanCreate(1, ["STUDENT"], 22, 22, ["STUDENT"]));
        Assert.False(UserManagementAccessPolicy.CanCreate(1, ["ADMIN"], null, 22, []));
    }

    [Fact]
    public void CanCreateRequiresPositiveMatchingScopeForScopedManagers()
    {
        Assert.False(UserManagementAccessPolicy.CanCreate(1, ["COORDINATOR"], null, 22, ["STUDENT"]));
        Assert.False(UserManagementAccessPolicy.CanCreate(1, ["COORDINATOR"], 0, 22, ["STUDENT"]));
        Assert.False(UserManagementAccessPolicy.CanCreate(1, ["COORDINATOR"], 22, 0, ["STUDENT"]));
    }

    [Fact]
    public void CoordinatorCanCreateRegularUserOnlyInOwnCourseScope()
    {
        Assert.True(UserManagementAccessPolicy.CanCreate(
            1, ["COORDINATOR"], 22, 22, ["STUDENT"]));
        Assert.False(UserManagementAccessPolicy.CanCreate(
            1, ["COORDINATOR"], 22, 23, ["STUDENT"]));
    }

    [Fact]
    public void AdminCanCreateNonAdminUserInAnotherCourseScope()
    {
        Assert.True(UserManagementAccessPolicy.CanCreate(
            1, ["ADMIN"], null, 99, ["COORDINATOR"]));
    }

    [Fact]
    public void CoordinatorCannotUpdateUserOutsideOwnCourseScope()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 23, ["STUDENT"], "ACTIVE"));
    }

    [Fact]
    public void CoordinatorCannotChangeStatusOrGrantAdmin()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["STUDENT"], "INACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["ADMIN"], "ACTIVE"));
    }

    [Fact]
    public void CanUpdateRejectsInvalidRequesterAndTarget()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(0, ["ADMIN"], null, target, 22, ["STUDENT"], "ACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["ADMIN"], null, null!, 22, ["STUDENT"], "ACTIVE"));
        target.Id = 0;
        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["ADMIN"], null, target, 22, ["STUDENT"], "ACTIVE"));
    }

    [Fact]
    public void CanUpdateRequiresPositiveScopeForScopedManagers()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["COORDINATOR"], null, target, 22, ["STUDENT"], "ACTIVE"));
        target.CampiCourseId = null;
        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["COORDINATOR"], 22, target, 22, ["STUDENT"], "ACTIVE"));
        target.CampiCourseId = 22;
        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["COORDINATOR"], 22, target, 0, ["STUDENT"], "ACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(1, ["COORDINATOR"], 22, target, 22, ["STUDENT", "SUPERVISOR"], "ACTIVE"));
    }

    [Fact]
    public void AdminCannotPromoteOrdinaryUserToAdmin()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["ADMIN"], null, target, 22, ["ADMIN"], "ACTIVE"));
    }

    [Fact]
    public void AdminMayEditExistingAdminWithoutChangingAdminRole()
    {
        var target = User(2, 22, "ADMIN", "ACTIVE");

        Assert.True(UserManagementAccessPolicy.CanUpdate(
            1, ["ADMIN"], null, target, 23, ["ADMIN"], "INACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["ADMIN"], null, target, 23, ["COORDINATOR"], "ACTIVE"));
    }

    [Fact]
    public void CoordinatorCannotEditAdministratorEvenInSameCourse()
    {
        var target = User(2, 22, "ADMIN", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["ADMIN"], "ACTIVE"));
    }

    [Theory]
    [InlineData("STUDENT", "STUDENT")]
    [InlineData("COORDINATOR", " ")]
    public void CanUpdateRequiresAManagerAndAtLeastOneRequestedRole(string requesterRole, string requestedRole)
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, [requesterRole], 22, target, 22, [requestedRole], "ACTIVE"));
    }

    [Fact]
    public void ScopedManagerMayUpdateOrdinaryUserWithoutChangingSecurityFields()
    {
        var target = User(2, 22, "STUDENT", "ACTIVE");

        Assert.True(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["STUDENT"], "ACTIVE"));
    }

    [Fact]
    public void UserMayUpdateOwnNonSecurityFieldsWithoutChangingRoleStatusOrScope()
    {
        var target = User(1, 22, "COORDINATOR", "ACTIVE");

        Assert.True(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["COORDINATOR"], "ACTIVE"));
    }

    [Fact]
    public void UserCannotChangeOwnRoleStatusOrScope()
    {
        var target = User(1, 22, "COORDINATOR", "ACTIVE");

        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["SUPERVISOR"], "ACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 22, ["COORDINATOR"], "INACTIVE"));
        Assert.False(UserManagementAccessPolicy.CanUpdate(
            1, ["COORDINATOR"], 22, target, 23, ["COORDINATOR"], "ACTIVE"));
    }

    private static UserEntity User(long id, long campiCourseId, string role, string status) => new()
    {
        Id = id,
        CampiCourseId = campiCourseId,
        Status = status,
        Profile = [new ProfileEntity { Role = role }]
    };
}
