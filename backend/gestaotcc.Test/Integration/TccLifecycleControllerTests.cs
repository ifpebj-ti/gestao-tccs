using System.Security.Claims;
using FluentValidation;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccAdvisorChange;
using gestaotcc.Domain.Entities.TccInvite;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Errors;
using gestaotcc.WebApi.Controllers;
using gestaotcc.WebApi.InputModel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace gestaotcc.Test.Integration;

public class TccLifecycleControllerTests
{
    private const long ProjectId = 12;
    private const string StudentEmail = "student@example.org";
    private const string AdvisorClaim = "24";
    private const string StudentClaim = "32";
    private static readonly RequestCancellationTccDTO Cancellation = new("Mudança no plano de estudos", ProjectId);
    private static readonly UpdateTccDTO Update = new("Novo título", "Resumo atualizado do projeto");
    private const string ChangeReason = "A área do projeto foi alterada durante o semestre.";
    private static readonly RequestAdvisorChangeDTO ChangeRequest = new(ProjectId, ChangeReason, null, "STUDENT");
    private readonly ITccGateway _projects = Substitute.For<ITccGateway>();
    private readonly IUserGateway _users = Substitute.For<IUserGateway>();
    private readonly IEmailGateway _email = Substitute.For<IEmailGateway>();
    private readonly IDocumentTypeGateway _documentTypes = Substitute.For<IDocumentTypeGateway>();
    private readonly TccEntity _project;
    private readonly TccAccessUseCase _access;

    public TccLifecycleControllerTests()
    {
        var advisor = Account(24, "ADVISOR", "advisor@example.org");
        var student = Account(32, "STUDENT", StudentEmail);
        _project = new TccEntity
        {
            Id = ProjectId,
            Title = "Projeto original",
            Status = "IN_PROGRESS",
            UserTccs = [Link(advisor), Link(student)]
        };
        _users.FindById(advisor.Id).Returns(advisor);
        _users.FindById(student.Id).Returns(student);
        _projects.FindTccById(ProjectId).Returns(_project);
        _projects.FindTccCancellation(ProjectId).Returns(_project);
        _access = new TccAccessUseCase(_projects, _users);
    }

    [Fact]
    public async Task StudentRequestsCancellationAndAdvisorCanReadAndApproveIt()
    {
        var requested = await Controller(StudentClaim).RequestCancellation(Cancellation, RequestUseCase(), _access);
        Assert.IsType<OkObjectResult>(requested.Result);
        Assert.Equal(Cancellation.Reason, _project.TccCancellation?.Reason);

        var advisor = Controller(AdvisorClaim);
        var details = await advisor.FindTccCancellation(ProjectId, FindUseCase(), _access);
        var payload = Assert.IsType<FindTccCancellationDTO>(Assert.IsType<OkObjectResult>(details.Result).Value);
        Assert.Equal(_project.Title, payload.TitleTCC);
        Assert.Equal(Cancellation.Reason, payload.ReasonCancellation);

        var approved = await advisor.ApproveCancellation(ProjectId, ApproveUseCase(), _access);
        Assert.IsType<OkObjectResult>(approved.Result);
        Assert.Equal("APPROVED", _project.TccCancellation?.Status);
        Assert.Equal("CANCELED", _project.Status);
        await _projects.Received(2).Update(_project);
    }

    [Theory]
    [InlineData(null, typeof(UnauthorizedResult))]
    [InlineData("invalid", typeof(UnauthorizedResult))]
    [InlineData("0", typeof(UnauthorizedResult))]
    [InlineData("99", typeof(NotFoundResult))]
    public async Task CancellationEndpointsRejectMissingIdentityAndOutsiders(string? claim, Type response)
    {
        var controller = Controller(claim);
        Assert.IsType(response, (await controller.RequestCancellation(Cancellation, RequestUseCase(), _access)).Result);
        Assert.IsType(response, (await controller.FindTccCancellation(ProjectId, FindUseCase(), _access)).Result);
        Assert.IsType(response, (await controller.ApproveCancellation(ProjectId, ApproveUseCase(), _access)).Result);
        await _projects.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task DuplicateCancellationIsAConflictAndMissingCancellationCannotBeApproved()
    {
        var advisor = Controller(AdvisorClaim);
        Assert.IsType<NotFoundObjectResult>((await advisor.FindTccCancellation(ProjectId, FindUseCase(), _access)).Result);
        Assert.IsType<ConflictObjectResult>((await advisor.ApproveCancellation(ProjectId, ApproveUseCase(), _access)).Result);

        var student = Controller(StudentClaim);
        Assert.IsType<OkObjectResult>((await student.RequestCancellation(Cancellation, RequestUseCase(), _access)).Result);
        var duplicate = await student.RequestCancellation(Cancellation with { Reason = "Outra justificativa" }, RequestUseCase(), _access);
        var problem = Assert.IsType<FormatDetails>(Assert.IsType<ConflictObjectResult>(duplicate.Result).Value);
        Assert.Equal(409, problem.Status);
        Assert.Equal("https://gestao.example.org/api/tcc", problem.Type);
        Assert.Equal(Cancellation.Reason, _project.TccCancellation?.Reason);
        await _projects.Received(1).Update(_project);
    }

    [Fact]
    public async Task InvalidCancellationAndUpdateDoNotReachPersistence()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Controller(StudentClaim).RequestCancellation(Cancellation with { Reason = "" }, RequestUseCase(), _access));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Controller(AdvisorClaim).Update(Update with { Title = "" }, ProjectId, UpdateUseCase(), _access));

        await _projects.DidNotReceive().FindTccById(Arg.Any<long>());
        await _projects.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task OnlyManagersCanUpdateTheProjectDetails()
    {
        Assert.IsType<UnauthorizedResult>((await Controller(null).Update(Update, ProjectId, UpdateUseCase(), _access)).Result);
        Assert.IsType<NotFoundResult>((await Controller(StudentClaim).Update(Update, ProjectId, UpdateUseCase(), _access)).Result);
        Assert.IsType<OkObjectResult>((await Controller(AdvisorClaim).Update(Update, ProjectId, UpdateUseCase(), _access)).Result);
        Assert.Equal(Update.Title, _project.Title);
        Assert.Equal(Update.Summary, _project.Summary);
        await _projects.Received(1).Update(_project);
    }

    [Fact]
    public async Task UpdateDoesNotPersistWhenTheProjectDisappearsAfterAuthorization()
    {
        _projects.FindTccById(ProjectId).Returns(_project, (TccEntity?)null);

        var result = await Controller(AdvisorClaim).Update(Update, ProjectId, UpdateUseCase(), _access);

        var response = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(500, response.StatusCode);
        Assert.Equal(500, Assert.IsType<FormatDetails>(response.Value).Status);
        await _projects.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task ResendOnlyUpdatesAnExistingInvitationForAManager()
    {
        var invitation = new TccInviteEntity { Email = StudentEmail, Code = "OLD001", ExpirationDate = DateTime.UtcNow.AddDays(-1) };
        _project.TccInvites.Add(invitation);
        var resend = new ResendInvitationCodeTccUseCase(_email, _projects, Substitute.For<IAppLoggerGateway<ResendInvitationCodeTccUseCase>>());

        Assert.IsType<UnauthorizedResult>((await Controller(null).ResendInvitationCode(ProjectId, StudentEmail, resend, _access)).Result);
        Assert.IsType<NotFoundResult>((await Controller(StudentClaim).ResendInvitationCode(ProjectId, StudentEmail, resend, _access)).Result);
        var advisor = Controller(AdvisorClaim);
        Assert.IsType<NotFoundObjectResult>((await advisor.ResendInvitationCode(ProjectId, "other@example.org", resend, _access)).Result);
        Assert.Equal("OLD001", invitation.Code);
        await _email.DidNotReceive().Send(Arg.Any<SendEmailDTO>());

        Assert.IsType<OkObjectResult>((await advisor.ResendInvitationCode(ProjectId, StudentEmail, resend, _access)).Result);
        Assert.True(invitation.IsValidCode);
        Assert.Equal(6, invitation.Code.Length);
        Assert.True(invitation.ExpirationDate > DateTime.UtcNow);
        await _projects.Received(1).UpdateTccInvite(invitation);
        await _email.Received(1).Send(Arg.Is<SendEmailDTO>(notice => notice.Recipient == StudentEmail));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task AdvisorChangesRequireAnIdentifiedRequester(string? claim)
    {
        var controller = Controller(claim);
        var change = await controller.RequestAdvisorChange(ChangeRequest, ChangeUseCase());
        var departure = await controller.RequestAdvisorDeparture(ProjectId, new(ChangeReason, 40), DepartureUseCase());
        Assert.IsType<UnauthorizedResult>(change.Result);
        Assert.IsType<UnauthorizedResult>(departure.Result);
        await _projects.DidNotReceive().FindTccById(Arg.Any<long>());
    }

    [Theory]
    [InlineData("", 40L)]
    [InlineData("Curta", 40L)]
    [InlineData(ChangeReason, 0L)]
    public async Task InvalidDepartureIsRejectedBeforeReadingTheProject(string reason, long suggestedAdvisor)
    {
        var result = await Controller(AdvisorClaim).RequestAdvisorDeparture(ProjectId, new(reason, suggestedAdvisor), DepartureUseCase());
        Assert.IsType<BadRequestObjectResult>(result.Result);
        await _projects.DidNotReceive().FindTccById(Arg.Any<long>());
    }

    [Theory]
    [InlineData("missing-project", 404)]
    [InlineData("duplicate", 409)]
    [InlineData("unassigned", 400)]
    [InlineData("wrong-requester", 403)]
    [InlineData("same-advisor", 400)]
    [InlineData("missing-replacement", 404)]
    [InlineData("save-failed", 500)]
    public async Task DepartureMapsDomainErrorsWithoutSendingANotice(string scenario, int status)
    {
        var replacement = Account(40, "ADVISOR", "replacement@example.org");
        if (scenario != "missing-replacement") _users.FindById(replacement.Id).Returns(replacement);

        if (scenario == "missing-project") _projects.FindTccById(ProjectId).Returns((TccEntity?)null);
        if (scenario == "duplicate") _projects.FindPendingAdvisorChange(ProjectId).Returns(new TccAdvisorChangeEntity());
        if (scenario == "unassigned") _project.UserTccs.Remove(_project.UserTccs.First());
        if (scenario == "save-failed")
            _projects.SaveAdvisorChange(Arg.Any<TccAdvisorChangeEntity>()).Returns(Task.FromException(new IOException("Test storage error")));

        var requester = scenario == "wrong-requester" ? StudentClaim : AdvisorClaim;
        var suggestion = scenario == "same-advisor" ? 24 : replacement.Id;
        var result = await Controller(requester).RequestAdvisorDeparture(ProjectId, new(ChangeReason, suggestion), DepartureUseCase());

        var response = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(status, Assert.IsType<FormatDetails>(response.Value).Status);
        await _email.DidNotReceive().Send(Arg.Any<SendEmailDTO>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeparturePersistsItsAnnexEvenIfTheLinkedAdvisorNoticeFails(bool notificationFails)
    {
        var replacement = Account(40, "ADVISOR", "replacement@example.org");
        _users.FindById(replacement.Id).Returns(replacement);
        var template = new DocumentTypeEntity { Id = 6, Name = "ANEXO V - AFASTAMENTO" };
        _documentTypes.FindAll().Returns([template]);
        _projects.Update(_project).Returns(_ =>
        {
            Assert.Single(_project.Documents).Id = 80;
            return Task.CompletedTask;
        });
        if (notificationFails)
            _email.Send(Arg.Any<SendEmailDTO>()).Returns(Task.FromException<ResultPattern<bool>>(new IOException("Correio indisponível")));

        var result = await Controller(AdvisorClaim).RequestAdvisorDeparture(ProjectId,
            new RequestAdvisorDepartureInputModel($" {ChangeReason} ", replacement.Id), DepartureUseCase());

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(template, Assert.Single(_project.Documents).DocumentType);
        await _projects.Received(1).SaveAdvisorChange(Arg.Is<TccAdvisorChangeEntity>(change =>
            change.TccId == ProjectId && change.CurrentAdvisorId == 24 && change.SuggestedAdvisorId == replacement.Id &&
            change.Reason == ChangeReason && change.Status == "PENDING_SIGNATURES" && change.DocumentId == 80));
        await _email.Received(1).Send(Arg.Is<SendEmailDTO>(notice => notice.Recipient == "advisor@example.org"));
    }

    [Theory]
    [InlineData("missing-project", 404)]
    [InlineData("duplicate", 409)]
    [InlineData("not-student", 403)]
    [InlineData("same-advisor", 400)]
    [InlineData("missing-replacement", 404)]
    [InlineData("save-failed", 500)]
    public async Task ReplacementMapsDomainErrorsWithoutCreatingAnAnnex(string scenario, int status)
    {
        if (scenario == "missing-project") _projects.FindTccById(ProjectId).Returns((TccEntity?)null);
        if (scenario == "duplicate") _projects.FindPendingAdvisorChange(ProjectId).Returns(new TccAdvisorChangeEntity());
        if (scenario == "save-failed")
            _projects.SaveAdvisorChange(Arg.Any<TccAdvisorChangeEntity>()).Returns(Task.FromException(new IOException("Test storage error")));

        var suggestion = scenario switch { "same-advisor" => 24L, "missing-replacement" => 40L, _ => (long?)null };
        var requester = scenario == "not-student" ? AdvisorClaim : StudentClaim;
        var result = await Controller(requester).RequestAdvisorChange(ChangeRequest with { SuggestedAdvisorId = suggestion }, ChangeUseCase());

        var response = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(status, Assert.IsType<FormatDetails>(response.Value).Status);
        await _projects.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task StudentCanRequestAndReadThePendingAdvisorReplacement()
    {
        var student = Controller(StudentClaim);
        var find = new FindPendingAdvisorChangeUseCase(_projects, Substitute.For<IAppLoggerGateway<FindPendingAdvisorChangeUseCase>>());
        Assert.IsType<NotFoundResult>((await Controller("99").GetPendingAdvisorChange(ProjectId, find, _access)).Result);
        Assert.IsType<UnauthorizedResult>((await Controller(null).GetPendingAdvisorChange(ProjectId, find, _access)).Result);
        Assert.Null(Assert.IsType<OkObjectResult>((await student.GetPendingAdvisorChange(ProjectId, find, _access)).Result).Value);

        _documentTypes.FindAll().Returns([new DocumentTypeEntity { Id = 8, Name = "ANEXO IX - Substituição" }]);
        _projects.SaveAdvisorChange(Arg.Any<TccAdvisorChangeEntity>()).Returns(call =>
        {
            var change = call.Arg<TccAdvisorChangeEntity>();
            _projects.FindPendingAdvisorChange(ProjectId).Returns(change);
            return Task.CompletedTask;
        });
        var result = await student.RequestAdvisorChange(ChangeRequest, ChangeUseCase());
        Assert.IsType<OkObjectResult>(result.Result);

        var pending = await student.GetPendingAdvisorChange(ProjectId, find, _access);
        var response = Assert.IsType<FindTccAdvisorChangeDTO>(Assert.IsType<OkObjectResult>(pending.Result).Value);
        Assert.Equal("STUDENT", response.RequesterRole);
        Assert.Equal(ChangeReason, response.Reason);
        Assert.Equal(24, response.CurrentAdvisorId);
        Assert.Equal("PENDING_SIGNATURES", response.Status);
        Assert.Single(_project.Documents);
    }

    private RequestCancellationTccUseCase RequestUseCase() => new(_projects, Substitute.For<IAppLoggerGateway<RequestCancellationTccUseCase>>());
    private ApproveCancellationTccUseCase ApproveUseCase() => new(_projects, Substitute.For<IAppLoggerGateway<ApproveCancellationTccUseCase>>());
    private FindTccCancellationUseCase FindUseCase() => new(_projects, Substitute.For<IAppLoggerGateway<FindTccCancellationUseCase>>());
    private UpdateTccUseCase UpdateUseCase() => new(_projects, Substitute.For<IAppLoggerGateway<UpdateTccUseCase>>());
    private RequestAdvisorChangeUseCase ChangeUseCase() =>
        new(_projects, _users, _documentTypes, Substitute.For<IAppLoggerGateway<RequestAdvisorChangeUseCase>>());
    private RequestAdvisorDepartureUseCase DepartureUseCase() =>
        new(_projects, _users, _documentTypes, _email, Substitute.For<IAppLoggerGateway<RequestAdvisorDepartureUseCase>>());

    private static UserEntity Account(long id, string role, string email) => new()
    {
        Id = id, Name = role, Status = "ACTIVE", Email = email, Profile = [new ProfileEntity { Role = role }]
    };

    private static UserTccEntity Link(UserEntity user) => new() { User = user, UserId = user.Id, Profile = user.Profile.Single() };

    private static TccController Controller(string? claim)
    {
        var identity = claim is null ? new ClaimsIdentity() : new ClaimsIdentity([new Claim("userId", claim)], "test");
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("gestao.example.org");
        context.Request.Path = "/api/tcc";
        return new TccController { ControllerContext = new ControllerContext { HttpContext = context } };
    }
}
