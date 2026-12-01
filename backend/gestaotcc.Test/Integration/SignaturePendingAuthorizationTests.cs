using System.Security.Claims;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Signature;
using gestaotcc.Domain.Dtos.Signature;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Errors;
using gestaotcc.Infra.Gateways;
using gestaotcc.WebApi.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace gestaotcc.Test.Integration;

public class SignaturePendingAuthorizationTests
{
    private const long AuthenticatedUserId = 56;
    private const long CampusScopeId = 78;

    [Theory]
    [InlineData("STUDENT")]
    [InlineData("ADVISOR")]
    [InlineData("BANKING")]
    [InlineData("LIBRARY")]
    public async Task NonManagementUsersCannotSelectAnotherUsersPendingQueue(string role)
    {
        var (controller, tccGateway, useCase) = CreateController(role, AuthenticatedUserId.ToString(), CampusScopeId.ToString());

        var response = await controller.FindAllPendingSignatures(999, useCase);

        var ok = Assert.IsType<OkObjectResult>(response.Result);
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<FindAllPendingSignatureDTO>>(ok.Value));
        await tccGateway.Received(1).FindAllTccByFilter(
            Arg.Is<TccFilterDTO>(filter => filter.UserId == AuthenticatedUserId), CampusScopeId);
    }

    [Theory]
    [InlineData("COORDINATOR")]
    [InlineData("SUPERVISOR")]
    public async Task ScopedManagersMayReadBroadQueueOnlyWithinTheirSessionScope(string role)
    {
        var (controller, tccGateway, useCase) = CreateController(role, AuthenticatedUserId.ToString(), CampusScopeId.ToString());

        var response = await controller.FindAllPendingSignatures(null, useCase);

        Assert.IsType<OkObjectResult>(response.Result);
        await tccGateway.Received(1).FindAllTccByFilter(
            Arg.Is<TccFilterDTO>(filter => filter.UserId == null), CampusScopeId);
    }

    [Fact]
    public async Task AdministratorMayReadTheBroadQueueWithoutCampusScope()
    {
        var (controller, tccGateway, useCase) = CreateController("ADMIN", AuthenticatedUserId.ToString(), null);

        var response = await controller.FindAllPendingSignatures(null, useCase);

        Assert.IsType<OkObjectResult>(response.Result);
        await tccGateway.Received(1).FindAllTccByFilter(
            Arg.Is<TccFilterDTO>(filter => filter.UserId == null), 0);
    }

    [Theory]
    [InlineData("COORDINATOR")]
    [InlineData("SUPERVISOR")]
    public async Task ScopedManagersWithoutCampusClaimAreForbidden(string role)
    {
        var (controller, tccGateway, useCase) = CreateController(role, AuthenticatedUserId.ToString(), null);

        var response = await controller.FindAllPendingSignatures(null, useCase);

        Assert.IsType<ForbidResult>(response.Result);
        await tccGateway.DidNotReceive().FindAllTccByFilter(Arg.Any<TccFilterDTO>(), Arg.Any<long>());
    }

    [Fact]
    public async Task MissingAuthenticatedUserIdIsRejected()
    {
        var (controller, tccGateway, useCase) = CreateController("STUDENT", null, CampusScopeId.ToString());

        var response = await controller.FindAllPendingSignatures(999, useCase);

        Assert.IsType<UnauthorizedResult>(response.Result);
        await tccGateway.DidNotReceive().FindAllTccByFilter(Arg.Any<TccFilterDTO>(), Arg.Any<long>());
    }

    private static (SignatureController Controller, ITccGateway TccGateway, FindAllPendingSignaturesUseCase UseCase)
        CreateController(string role, string? userId, string? campusScope)
    {
        var tccGateway = Substitute.For<ITccGateway>();
        tccGateway.FindAllTccByFilter(Arg.Any<TccFilterDTO>(), Arg.Any<long>())
            .Returns(Task.FromResult(new List<TccEntity>()));

        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (userId is not null) claims.Add(new Claim("userId", userId));
        if (campusScope is not null) claims.Add(new Claim("campiCourseId", campusScope));

        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };
        var controller = new SignatureController(new TccFilesUseCase(
            tccGateway,
            Substitute.For<IUserGateway>(),
            Substitute.For<IStorageGateway>()))
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var useCase = new FindAllPendingSignaturesUseCase(
            tccGateway,
            Substitute.For<IDocumentTypeGateway>(),
            Substitute.For<IAppLoggerGateway<FindAllPendingSignaturesUseCase>>());

        return (controller, tccGateway, useCase);
    }
}
