using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;
using NSubstitute;

namespace gestaotcc.Test.UseCases.Tcc;

public class SubmitTccProposalUseCaseTests
{
    private readonly IUserGateway _userGateway = Substitute.For<IUserGateway>();
    private readonly ITccGateway _tccGateway = Substitute.For<ITccGateway>();
    private readonly IProfileGateway _profileGateway = Substitute.For<IProfileGateway>();
    private readonly IEmailGateway _emailGateway = Substitute.For<IEmailGateway>();
    private readonly ISemesterGateway _semesterGateway = Substitute.For<ISemesterGateway>();
    private readonly IAppLoggerGateway<SubmitTccProposalUseCase> _logger = Substitute.For<IAppLoggerGateway<SubmitTccProposalUseCase>>();

    private readonly SubmitTccProposalUseCase _useCase;

    public SubmitTccProposalUseCaseTests()
    {
        _useCase = new SubmitTccProposalUseCase(_userGateway, _tccGateway, _profileGateway, _emailGateway, _semesterGateway, _logger);
    }

    [Theory]
    [InlineData("COORDINATOR", "ACTIVE", 7)]
    [InlineData("SUPERVISOR", "ACTIVE", 7)]
    [InlineData("ADVISOR", "INACTIVE", 7)]
    [InlineData("ADVISOR", "ACTIVE", 8)]
    [InlineData("ADVISOR", "ACTIVE", null)]
    public async Task SubmitRejectsIneligibleAdvisor(string role, string status, int campiCourseId)
    {
        _userGateway.FindById(1).Returns(new UserEntity { Id = 1, CampiCourseId = 7, Profile = [new() { Role = "STUDENT" }] });
        _userGateway.FindById(2).Returns(new UserEntity { Id = 2, CampiCourseId = campiCourseId, Status = status, Profile = [new() { Role = role }] });

        Assert.Equal(400, (await _useCase.Execute(new("Proposta", "Resumo", 2), 1)).ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().Save(Arg.Any<TccEntity>());
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, " ORIENTADOR@example.com ")]
    public async Task SubmitKeepsAdvisorSeparateFromStudents(long advisorId, string? invitedEmail)
    {
        _userGateway.FindById(1).Returns(new UserEntity
        {
            Id = 1, Email = "aluna@example.com", CampiCourseId = 7, Status = "ACTIVE",
            Profile = [new() { Role = "STUDENT" }, new() { Role = "ADVISOR" }]
        });
        _userGateway.FindById(2).Returns(new UserEntity
        {
            Id = 2, Email = "orientador@example.com", CampiCourseId = 7, Status = "ACTIVE",
            Profile = [new() { Role = "ADVISOR" }]
        });
        _tccGateway.FindAllTccByFilter(Arg.Any<TccFilterDTO>(), 0).Returns(new List<TccEntity>());

        var result = await _useCase.Execute(new("Proposta", "Resumo", advisorId, invitedEmail is null ? [] : [invitedEmail]), 1);

        Assert.Equal(400, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().Save(Arg.Any<TccEntity>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_ShouldSaveProposalEvenIfTheAdvisorNoticeFails(bool notificationFails)
    {
        // Arrange
        var student = new UserEntity
        {
            Id = 1,
            Name = "Aluno Silva",
            CampiCourseId = 7,
            Email = "aluno@discente.ifpe.edu.br",
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
        };

        var advisor = new UserEntity
        {
            Id = 2,
            Name = "Prof. Orientador",
            Status = "ACTIVE",
            CampiCourseId = 7,
            Email = "orientador@ifpe.edu.br",
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.ADVISOR.ToString() } }
        };

        _userGateway.FindById(1).Returns(Task.FromResult<UserEntity?>(student));
        _userGateway.FindById(2).Returns(Task.FromResult<UserEntity?>(advisor));
        _tccGateway.FindAllTccByFilter(Arg.Any<TccFilterDTO>(), Arg.Any<long>()).Returns(Task.FromResult(new List<TccEntity>()));
        _tccGateway.Save(Arg.Any<TccEntity>()).Returns(Task.CompletedTask);
        _emailGateway.Send(Arg.Any<SendEmailDTO>()).Returns(_ => notificationFails
            ? Task.FromException<ResultPattern<bool>>(new IOException("Correio indisponível"))
            : Task.FromResult(ResultPattern<bool>.SuccessResult(true)));
        _semesterGateway.FindActive().Returns(Task.FromResult(new List<SemesterEntity>
        {
            new SemesterEntity { Id = 1, Name = "2026.2", IsActive = true }
        }));

        var dto = new SubmitTccProposalDTO("Novo TCC sobre IA", "Resumo detalhado", 2);

        // Act
        var result = await _useCase.Execute(dto, 1);

        // Assert
        Assert.True(result.IsSuccess);
        await _tccGateway.Received(1).Save(Arg.Is<TccEntity>(t =>
            t.Title == "Novo TCC sobre IA" &&
            t.Status == StatusTccType.PENDING_APPROVAL.ToString() &&
            t.Step == StepTccType.PROPOSAL_REGISTRATION.ToString() &&
            t.UserTccs.Count == 2));
        await _emailGateway.Received(1).Send(Arg.Is<SendEmailDTO>(notice => notice.Recipient == advisor.Email));
    }

    [Theory]
    [InlineData(8, false, 400)]
    [InlineData(7, true, 409)]
    public async Task Execute_ShouldRejectAnIneligibleParticipantBeforeSaving(long courseId, bool hasActiveTcc, int status)
    {
        var studentProfile = new ProfileEntity { Role = "STUDENT" };
        var student = new UserEntity
        {
            Id = 1, CampiCourseId = 7, Email = "student@example.com", Status = "ACTIVE", Profile = [studentProfile]
        };
        var advisor = new UserEntity
        {
            Id = 2, CampiCourseId = 7, Email = "advisor@example.com", Status = "ACTIVE",
            Profile = [new ProfileEntity { Role = "ADVISOR" }]
        };
        var participant = new UserEntity
        {
            Id = 3, CampiCourseId = courseId, Email = "participant@example.com", Status = "ACTIVE", Profile = [studentProfile]
        };
        _userGateway.FindById(student.Id).Returns(student);
        _userGateway.FindById(advisor.Id).Returns(advisor);
        _userGateway.FindProposalParticipantByEmail(participant.Email).Returns(participant);
        _tccGateway.FindAllTccByFilter(new TccFilterDTO(student.Id, null), 0).Returns([]);
        _tccGateway.FindAllTccByFilter(new TccFilterDTO(participant.Id, null), 0).Returns(hasActiveTcc
            ? [new TccEntity { Id = 10, Status = "IN_PROGRESS" }]
            : []);

        var result = await _useCase.Execute(new("Proposta", "Resumo", advisor.Id, [participant.Email]), student.Id);

        Assert.Equal(status, result.ErrorDetails?.Status);
        await _tccGateway.DidNotReceive().Save(Arg.Any<TccEntity>());
        await _emailGateway.DidNotReceive().Send(Arg.Any<SendEmailDTO>());
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenStudentNotFound()
    {
        // Arrange
        _userGateway.FindById(99).Returns(Task.FromResult<UserEntity?>(null));
        var dto = new SubmitTccProposalDTO("Título", "Resumo", 2);

        // Act
        var result = await _useCase.Execute(dto, 99);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenUserIsNotStudent()
    {
        // Arrange
        var nonStudent = new UserEntity
        {
            Id = 1,
            Name = "Docente",
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.ADVISOR.ToString() } }
        };
        _userGateway.FindById(1).Returns(Task.FromResult<UserEntity?>(nonStudent));
        var dto = new SubmitTccProposalDTO("Título", "Resumo", 2);

        // Act
        var result = await _useCase.Execute(dto, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(403, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenAdvisorNotFound()
    {
        // Arrange
        var student = new UserEntity
        {
            Id = 1,
            Name = "Aluno",
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
        };
        _userGateway.FindById(1).Returns(Task.FromResult<UserEntity?>(student));
        _userGateway.FindById(999).Returns(Task.FromResult<UserEntity?>(null));

        var dto = new SubmitTccProposalDTO("Título", "Resumo", 999);

        // Act
        var result = await _useCase.Execute(dto, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenStudentAlreadyHasActiveTcc()
    {
        // Arrange
        var student = new UserEntity
        {
            Id = 1,
            Name = "Aluno",
            CampiCourseId = 7,
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.STUDENT.ToString() } }
        };
        var advisor = new UserEntity
        {
            Id = 2,
            Name = "Orientador",
            Status = "ACTIVE",
            CampiCourseId = 7,
            Profile = new List<ProfileEntity> { new ProfileEntity { Role = RoleType.ADVISOR.ToString() } }
        };

        var activeTcc = new TccEntity { Id = 10, Status = StatusTccType.IN_PROGRESS.ToString() };

        _userGateway.FindById(1).Returns(Task.FromResult<UserEntity?>(student));
        _userGateway.FindById(2).Returns(Task.FromResult<UserEntity?>(advisor));
        _tccGateway.FindAllTccByFilter(Arg.Any<TccFilterDTO>(), Arg.Any<long>()).Returns(Task.FromResult(new List<TccEntity> { activeTcc }));

        var dto = new SubmitTccProposalDTO("Título", "Resumo", 2);

        // Act
        var result = await _useCase.Execute(dto, 1);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
    }
}
