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
