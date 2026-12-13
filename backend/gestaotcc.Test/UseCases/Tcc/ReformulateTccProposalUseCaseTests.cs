using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Tcc;

public class ReformulateTccProposalUseCaseTests
{
    private readonly IUserGateway _userGateway = Substitute.For<IUserGateway>();
    private readonly ITccGateway _tccGateway = Substitute.For<ITccGateway>();
    private readonly IEmailGateway _emailGateway = Substitute.For<IEmailGateway>();
    private readonly IAppLoggerGateway<ReformulateTccProposalUseCase> _logger = Substitute.For<IAppLoggerGateway<ReformulateTccProposalUseCase>>();

    private readonly ReformulateTccProposalUseCase _useCase;

    public ReformulateTccProposalUseCaseTests()
    {
        _useCase = new ReformulateTccProposalUseCase(_userGateway, _tccGateway, _emailGateway, _logger);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_ShouldSaveTheReformulationEvenIfTheAdvisorNoticeFails(bool notificationFails)
    {
        // Arrange
        var advisor = new UserEntity { Id = 10, Name = "Advisor", Email = "adv@ifpe.edu.br", CampiCourseId = 7, Status = "ACTIVE", Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.ADVISOR.ToString() } } };
        var student = new UserEntity { Id = 1, Name = "Student", Email = "stu@ifpe.edu.br", CampiCourseId = 7, Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.STUDENT.ToString() } } };

        var tcc = new TccEntity
        {
            Id = 5,
            Title = "Antigo Título",
            Summary = "Antigo Resumo",
            Status = StatusTccType.REJECTED.ToString(),
            RejectionReason = "Escopo muito amplo."
        };

        tcc.UserTccs = new List<UserTccEntity>
        {
            new UserTccEntity { TccId = 5, UserId = 10, User = advisor, Profile = new ProfileEntity { Role = RoleType.ADVISOR.ToString() } },
            new UserTccEntity { TccId = 5, UserId = 1, User = student, Profile = new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
        };

        _tccGateway.FindTccById(5).Returns(Task.FromResult<TccEntity?>(tcc));
        _tccGateway.Update(Arg.Any<TccEntity>()).Returns(Task.CompletedTask);
        _emailGateway.Send(Arg.Any<SendEmailDTO>()).Returns(_ => notificationFails
            ? Task.FromException<ResultPattern<bool>>(new IOException("Correio indisponível"))
            : Task.FromResult(ResultPattern<bool>.SuccessResult(true)));

        var dto = new ReformulateTccProposalDTO("Novo Título Ajustado", "Novo Resumo Focado");

        // Act
        var result = await _useCase.Execute(5, dto, 1);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Novo Título Ajustado", tcc.Title);
        Assert.Equal("Novo Resumo Focado", tcc.Summary);
        Assert.Equal(StatusTccType.PENDING_APPROVAL.ToString(), tcc.Status);
        Assert.Null(tcc.RejectionReason);
        await _tccGateway.Received(1).Update(tcc);
        await _emailGateway.Received(1).Send(Arg.Is<SendEmailDTO>(notice => notice.Recipient == advisor.Email));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_ShouldReplaceTheAdvisorAndRenewParticipantConsentOnlyWhenTheGroupIsAvailable(bool participantHasActiveTcc)
    {
        var studentProfile = new ProfileEntity { Role = "STUDENT" };
        var advisorProfile = new ProfileEntity { Role = "ADVISOR" };
        var student = new UserEntity { Id = 1, CampiCourseId = 7, Email = "student@example.com" };
        var participant = new UserEntity { Id = 2, CampiCourseId = 7, Email = "partner@example.com" };
        var oldAdvisor = new UserEntity { Id = 10, CampiCourseId = 7, Email = "previous@example.com" };
        var newAdvisor = new UserEntity
        {
            Id = 11, CampiCourseId = 7, Email = "advisor@example.com", Status = "ACTIVE", Profile = [advisorProfile]
        };
        var invitation = new ProposalParticipantEntity
        {
            Email = participant.Email, UserId = participant.Id, Status = "ACCEPTED", RespondedAt = DateTime.UtcNow
        };
        var tcc = new TccEntity
        {
            Id = 5, Title = "Original", Status = "REJECTED",
            ParticipantInvitations = [invitation],
            UserTccs =
            [
                new UserTccEntity { UserId = student.Id, User = student, Profile = studentProfile },
                new UserTccEntity { UserId = participant.Id, User = participant, Profile = studentProfile },
                new UserTccEntity { UserId = oldAdvisor.Id, User = oldAdvisor, Profile = advisorProfile }
            ]
        };
        _tccGateway.FindTccById(tcc.Id).Returns(tcc);
        _userGateway.FindById(newAdvisor.Id).Returns(newAdvisor);
        _tccGateway.FindAllTccByFilter(new TccFilterDTO(student.Id, null), 0).Returns([tcc]);
        _tccGateway.FindAllTccByFilter(new TccFilterDTO(participant.Id, null), 0).Returns(participantHasActiveTcc
            ? [new TccEntity { Id = 6, Status = "IN_PROGRESS" }]
            : [tcc]);

        var result = await _useCase.Execute(tcc.Id, new("Revisado", "Resumo", newAdvisor.Id), student.Id);

        if (participantHasActiveTcc)
        {
            Assert.Equal(409, result.ErrorDetails?.Status);
            Assert.Equal("Original", tcc.Title);
            Assert.Equal("ACCEPTED", invitation.Status);
            await _tccGateway.DidNotReceive().Update(tcc);
        }
        else
        {
            Assert.True(result.IsSuccess);
            Assert.Equal("AWAITING_PARTICIPANTS", tcc.Status);
            Assert.Equal("PENDING", invitation.Status);
            Assert.Null(invitation.RespondedAt);
            Assert.Same(newAdvisor, Assert.Single(tcc.UserTccs, member => member.Profile.Role == "ADVISOR").User);
            Assert.DoesNotContain(tcc.UserTccs, member => member.UserId == participant.Id);
            await _tccGateway.Received(1).Update(tcc);
        }

        await _emailGateway.DidNotReceive().Send(Arg.Any<SendEmailDTO>());
    }

    [Fact]
    public async Task ExecuteRejectsTheStudentAsReplacementAdvisorBeforeChangingTheProposal()
    {
        var student = new UserEntity
        {
            Id = 1, CampiCourseId = 7, Status = "ACTIVE",
            Profile = [new() { Role = "STUDENT" }, new() { Role = "ADVISOR" }]
        };
        var tcc = new TccEntity
        {
            Id = 5, Title = "Título original", Status = "REJECTED",
            UserTccs = [new() { User = student, UserId = student.Id, Profile = student.Profile.First() }]
        };
        _userGateway.FindById(student.Id).Returns(student);
        _tccGateway.FindTccById(tcc.Id).Returns(tcc);

        var result = await _useCase.Execute(tcc.Id, new("Novo título", "Novo resumo", student.Id), student.Id);

        Assert.Equal(400, result.ErrorDetails?.Status);
        Assert.Equal("Título original", tcc.Title);
        Assert.Equal("REJECTED", tcc.Status);
        await _tccGateway.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenTccNotFound()
    {
        // Arrange
        _tccGateway.FindTccById(99).Returns(Task.FromResult<TccEntity?>(null));
        var dto = new ReformulateTccProposalDTO("Título", "Resumo");

        // Act
        var result = await _useCase.Execute(99, dto, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenUserIsNotStudentOfTcc()
    {
        // Arrange
        var tcc = new TccEntity
        {
            Id = 5,
            Status = StatusTccType.REJECTED.ToString(),
            UserTccs = new List<UserTccEntity>
            {
                new UserTccEntity { UserId = 2, Profile = new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
            }
        };
        _tccGateway.FindTccById(5).Returns(Task.FromResult<TccEntity?>(tcc));
        var dto = new ReformulateTccProposalDTO("Título", "Resumo");

        // Act
        var result = await _useCase.Execute(5, dto, 99);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(403, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenTccIsNotInRejectedStatus()
    {
        // Arrange
        var tcc = new TccEntity
        {
            Id = 5,
            Status = StatusTccType.IN_PROGRESS.ToString(),
            UserTccs = new List<UserTccEntity>
            {
                new UserTccEntity { UserId = 1, Profile = new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
            }
        };
        _tccGateway.FindTccById(5).Returns(Task.FromResult<TccEntity?>(tcc));
        var dto = new ReformulateTccProposalDTO("Título", "Resumo");

        // Act
        var result = await _useCase.Execute(5, dto, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }
}
