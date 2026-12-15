using gestaotcc.Application.Gateways;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccBankingMember;
using gestaotcc.Domain.Entities.TccSchedule;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Errors;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace gestaotcc.Test.UseCases.Tcc;

public class EditScheduleTccUseCaseTests
{
    private readonly ITccGateway _tccGateway = Substitute.For<ITccGateway>();
    private readonly IUserGateway _userGateway = Substitute.For<IUserGateway>();
    private readonly IProfileGateway _profileGateway = Substitute.For<IProfileGateway>();
    private readonly IEmailGateway _emailGateway = Substitute.For<IEmailGateway>();
    private readonly IStorageGateway _storageGateway = Substitute.For<IStorageGateway>();
    private readonly IAppLoggerGateway<EditScheduleTccUseCase> _logger = Substitute.For<IAppLoggerGateway<EditScheduleTccUseCase>>();
    private readonly EditScheduleTccUseCase _useCase;

    public EditScheduleTccUseCaseTests()
    {
        _useCase = new EditScheduleTccUseCase(
            _tccGateway,
            _logger,
            _userGateway,
            _profileGateway,
            _emailGateway,
            _storageGateway);
    }

    [Fact]
    public async Task Execute_ShouldReturnNotFound_WhenTccNotFound()
    {
        _tccGateway.FindTccScheduling(Arg.Any<long>()).Returns(Task.FromResult<TccEntity?>(null));

        var dto = new ScheduleTccDTO(null, null, null, 1);
        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.ErrorDetails?.Status);
        Assert.Equal("TCC não encontrado", result.Message);
    }

    [Fact]
    public async Task Execute_ShouldReturnForbidden_WhenUserIsNotAdvisor()
    {
        var tcc = new TccEntity { Id = 1, TccSchedule = new TccScheduleEntity() };
        tcc.UserTccs.Add(new UserTccEntity { UserId = 99, Profile = new ProfileEntity { Role = "ADVISOR" } });
        _tccGateway.FindTccScheduling(1).Returns(tcc);

        var dto = new ScheduleTccDTO(null, null, null, 1);
        var result = await _useCase.Execute(dto, 10); // user 10 não é orientador

        Assert.False(result.IsSuccess);
        Assert.Equal(403, result.ErrorDetails?.Status);
        Assert.Equal("Somente o orientador deste TCC pode gerenciar a banca.", result.Message);
    }

    [Fact]
    public async Task Execute_ShouldReturnConflict_WhenTccScheduleIsNull()
    {
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = null });
        _tccGateway.FindTccScheduling(Arg.Any<long>()).Returns(Task.FromResult<TccEntity?>(tcc));

        var dto = new ScheduleTccDTO(null, null, null, 1);
        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.ErrorDetails?.Status);
        Assert.Equal("TCC ainda não possui agendamento de defesa", result.Message);
    }

    [Fact]
    public async Task Execute_ShouldUpdateSchedule_WhenDataIsValid()
    {
        var originalDate = DateTime.UtcNow.AddDays(1);
        var tccSchedule = new TccScheduleEntity { ScheduledDate = originalDate, Location = "Old Location" };
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = tccSchedule });

        _tccGateway.FindTccScheduling(Arg.Any<long>()).Returns(Task.FromResult<TccEntity?>(tcc));
        _tccGateway.Update(Arg.Any<TccEntity>()).Returns(Task.CompletedTask);

        var newDate = new DateOnly(originalDate.Year, originalDate.Month, originalDate.Day);
        var newTime = new TimeOnly(originalDate.Hour, originalDate.Minute);
        var newLocation = "New Location";

        var dto = new ScheduleTccDTO(newDate, newTime, newLocation, 1);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess);
        Assert.Equal("Operação realizada com sucesso.", result.Message);
        Assert.Equal(DateTimeKind.Utc, tcc.TccSchedule.ScheduledDate.Kind);
        Assert.Equal(newLocation, tcc.TccSchedule.Location);
        await _tccGateway.Received(1).Update(tcc);
    }

    [Fact]
    public async Task Execute_ShouldReturnBadRequest_WhenSamePersonAddedTwice()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow, Location = "Sala" };
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = tccSchedule });
        _tccGateway.FindTccScheduling(1).Returns(tcc);

        var duplicateMembers = new List<BankingMemberDto>
        {
            new("Prof A", "profa@teste.com", "Examinador Externo"),
            new("Prof A", "profa@teste.com", "Examinador Externo")
        };
        var dto = new ScheduleTccDTO(null, null, null, 1, duplicateMembers);

        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.ErrorDetails?.Status);
        Assert.Equal("A mesma pessoa não pode ser adicionada mais de uma vez à banca.", result.Message);
    }

    [Theory]
    [InlineData("INACTIVE", "ADVISOR")]
    [InlineData("ACTIVE", "STUDENT")]
    [InlineData("ACTIVE", null)]
    public async Task Execute_ShouldReturnBadRequest_WhenSelectedInternalUserIsNotActiveAdvisor(string status, string? role)
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow, Location = "Sala" };
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = tccSchedule });
        _tccGateway.FindTccScheduling(1).Returns(tcc);

        _userGateway.FindById(20).Returns(new UserEntity
        {
            Id = 20,
            Status = status,
            Profile = role is null ? null! : [new ProfileEntity { Role = role }]
        });

        var members = new List<BankingMemberDto>
        {
            new("Prof Inativo", "inativo@teste.com", "Examinador Interno", 20)
        };
        var dto = new ScheduleTccDTO(null, null, null, 1, members);

        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.ErrorDetails?.Status);
        Assert.Equal("O usuário selecionado não é um orientador ativo.", result.Message);
        await _tccGateway.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task Execute_ShouldUpdateMembersAndSyncBanking_WhenValidMembersProvided()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow.AddDays(2), Location = "Auditório" };
        var advisorUser = new UserEntity { Id = 1, Name = "Orientador", Email = "orientador@teste.com" };
        var tcc = new TccEntity { Id = 1, TccSchedule = tccSchedule };
        tcc.UserTccs.Add(new UserTccEntity { UserId = 1, User = advisorUser, Profile = new ProfileEntity { Role = "ADVISOR" } });

        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(new ProfileEntity { Id = 3, Role = "BANKING" });

        var internalUser = new UserEntity
        {
            Id = 20,
            Name = "Prof Interno Ativo",
            Email = "interno@teste.com",
            Status = "ACTIVE",
            Profile = new List<ProfileEntity> { new() { Role = "ADVISOR" } }
        };
        _userGateway.FindById(20).Returns(internalUser);
        _userGateway.FindByEmail("externo@teste.com").Returns((UserEntity?)null);

        var members = new List<BankingMemberDto>
        {
            new(internalUser.Name, internalUser.Email, "Examinador Interno", 20),
            new("Prof Externo", "externo@teste.com", "Examinador Externo")
        };
        var dto = new ScheduleTccDTO(null, null, "Auditório 2", 1, members);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess);
        await _tccGateway.Received(1).Update(tcc);
        Assert.Contains(tcc.BankingMembers, m => m.Email == "interno@teste.com");
        Assert.Contains(tcc.BankingMembers, m => m.Email == "externo@teste.com");
        Assert.Contains(tcc.BankingMembers, m => m.Email == advisorUser.Email);
    }

    [Fact]
    public async Task Execute_ShouldReturnFailure_WhenExceptionOccurs()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow, Location = "Location" };
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = tccSchedule });

        _tccGateway.FindTccScheduling(Arg.Any<long>()).Returns(Task.FromResult<TccEntity?>(tcc));
        _tccGateway.Update(Arg.Any<TccEntity>()).Throws(new Exception("DB error"));

        var dto = new ScheduleTccDTO(null, null, "New Location", 1);

        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.ErrorDetails?.Status);
        Assert.Equal("Erro ao editar agendamento de defesa do TCC", result.Message);
    }

    [Fact]
    public async Task Execute_ShouldReturnBadRequest_WhenInternalMemberEmailBelongsToInactiveUser()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow, Location = "Sala" };
        var tcc = AdvisorTcc(new TccEntity { TccSchedule = tccSchedule });
        _tccGateway.FindTccScheduling(1).Returns(tcc);

        _userGateway.FindByEmail("inativo@teste.com").Returns(new UserEntity
        {
            Id = 40,
            Email = "inativo@teste.com",
            Status = "INACTIVE"
        });

        var members = new List<BankingMemberDto>
        {
            new("Prof Inativo", "inativo@teste.com", "Examinador Interno")
        };
        var dto = new ScheduleTccDTO(null, null, null, 1, members);

        var result = await _useCase.Execute(dto, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.ErrorDetails?.Status);
        Assert.Equal("O e-mail informado pertence a uma conta inativa.", result.Message);
    }

    [Fact]
    public async Task Execute_ShouldRetainAndUpdateExistingMembers_AndRemoveOldMembers()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow.AddDays(2), Location = "Sala 101" };
        var advisorUser = new UserEntity { Id = 1, Name = "Orientador", Email = "orientador@teste.com" };
        var tcc = new TccEntity { Id = 1, TccSchedule = tccSchedule };
        tcc.UserTccs.Add(new UserTccEntity { UserId = 1, User = advisorUser, Profile = new ProfileEntity { Role = "ADVISOR" } });

        // Membro antigo existente que será retido
        var retainedOldMember = new TccBankingMemberEntity("Antigo Retido", "retido@teste.com", "Examinador Externo", "token-ret", 1);
        // Membro antigo que será removido (não enviado no DTO)
        var removedOldMember = new TccBankingMemberEntity("Antigo Removido", "removido@teste.com", "Examinador Externo", "token-rem", 1);
        tcc.BankingMembers.Add(retainedOldMember);
        tcc.BankingMembers.Add(removedOldMember);

        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(new ProfileEntity { Id = 3, Role = "BANKING" });
        _userGateway.FindByEmail("retido@teste.com").Returns((UserEntity?)null);

        var members = new List<BankingMemberDto>
        {
            new("Novo Nome Retido", "retido@teste.com", "Examinador Externo")
        };
        var dto = new ScheduleTccDTO(null, null, "Sala 102", 1, members);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess);
        await _tccGateway.Received(1).Update(tcc);
        Assert.Contains(tcc.BankingMembers, m => m.Email == "retido@teste.com" && m.Name == "Novo Nome Retido");
        Assert.DoesNotContain(tcc.BankingMembers, m => m.Email == "removido@teste.com");
    }

    [Fact]
    public async Task Execute_ShouldDownloadTccFileAndAttachToEmails_WhenTccFileExists()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow.AddDays(2), Location = "Auditório" };
        var advisorUser = new UserEntity { Id = 1, Name = "Orientador", Email = "orientador@teste.com" };
        var tcc = new TccEntity
        {
            Id = 1,
            Title = "TCC com Arquivo",
            TccFile = "filled/tcc_final.pdf",
            TccSchedule = tccSchedule
        };
        tcc.UserTccs.Add(new UserTccEntity { UserId = 1, User = advisorUser, Profile = new ProfileEntity { Role = "ADVISOR" } });

        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(new ProfileEntity { Id = 3, Role = "BANKING" });
        _storageGateway.Download("filled/tcc_final.pdf", false).Returns(new byte[] { 1, 2, 3, 4 });
        _userGateway.FindByEmail("ext@teste.com").Returns((UserEntity?)null);

        var members = new List<BankingMemberDto>
        {
            new("Membro Ext", "ext@teste.com", "Examinador Externo")
        };
        var dto = new ScheduleTccDTO(null, null, "Auditório", 1, members);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess);
        await _storageGateway.Received().Download("filled/tcc_final.pdf", false);
    }

    [Fact]
    public async Task Execute_ShouldHandleExceptionInDownloadTccFile_Gracefully()
    {
        var tccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow.AddDays(2), Location = "Auditório" };
        var advisorUser = new UserEntity { Id = 1, Name = "Orientador", Email = "orientador@teste.com" };
        var tcc = new TccEntity
        {
            Id = 1,
            Title = "TCC com Arquivo",
            TccFile = "filled/tcc_final.pdf",
            TccSchedule = tccSchedule
        };
        tcc.UserTccs.Add(new UserTccEntity { UserId = 1, User = advisorUser, Profile = new ProfileEntity { Role = "ADVISOR" } });

        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(new ProfileEntity { Id = 3, Role = "BANKING" });
        _storageGateway.Download("filled/tcc_final.pdf", false).Throws(new Exception("Storage indisponível"));
        _userGateway.FindByEmail("ext@teste.com").Returns((UserEntity?)null);

        var members = new List<BankingMemberDto>
        {
            new("Membro Ext", "ext@teste.com", "Examinador Externo")
        };
        var dto = new ScheduleTccDTO(null, null, "Auditório", 1, members);

        var result = await _useCase.Execute(dto, 1);

        // Deve capturar o erro de storage no TryLoadTccAttachment e prosseguir normalmente com sucesso
        Assert.True(result.IsSuccess);
        await _tccGateway.Received(1).Update(tcc);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_ShouldRequireTheInternalExaminerLookupAndBankingProfile(bool hasUserGateway)
    {
        var tcc = AdvisorTcc(new TccEntity { Id = 1, TccSchedule = new TccScheduleEntity() });
        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns((ProfileEntity?)null);
        _userGateway.FindById(20).Returns(new UserEntity
        {
            Id = 20,
            Name = "Examinador",
            Email = "examiner@example.com",
            Status = "ACTIVE",
            Profile = [new ProfileEntity { Role = "ADVISOR" }]
        });
        var useCase = new EditScheduleTccUseCase(_tccGateway, _logger,
            hasUserGateway ? _userGateway : null, _profileGateway);
        var dto = new ScheduleTccDTO(null, null, null, 1,
            [new BankingMemberDto("Examinador", "examiner@example.com", "Examinador Interno", 20)]);

        var result = await useCase.Execute(dto, 1);

        Assert.Equal(500, result.ErrorDetails?.Status);
        Assert.Equal(hasUserGateway ? "Perfil de banca não encontrado." : "Não foi possível validar o examinador interno.",
            result.Message);
        await _tccGateway.DidNotReceive().Update(Arg.Any<TccEntity>());
    }

    [Fact]
    public async Task Execute_ShouldRenewAnExternalInviteAndRemoveTheObsoleteBankingLink()
    {
        var tcc = AdvisorTcc(new TccEntity { Id = 1, TccSchedule = new TccScheduleEntity { Location = "Sala 1" } });
        var advisor = new UserEntity { Id = 1, Name = "Orientadora", Email = "advisor@example.com" };
        tcc.UserTccs.Single().User = advisor;
        var profile = new ProfileEntity { Id = 3, Role = "BANKING" };
        var previousExaminer = new UserEntity { Id = 30, Name = "Examinador anterior", Email = "former@example.com" };
        var obsoleteLink = new UserTccEntity { User = previousExaminer, UserId = previousExaminer.Id, Profile = profile };
        tcc.UserTccs.Add(obsoleteLink);
        var advisorMember = new TccBankingMemberEntity(advisor.Name, advisor.Email, "Orientador(a)", "advisor", 1);
        tcc.BankingMembers.Add(advisorMember);
        tcc.BankingMembers.Add(new TccBankingMemberEntity(previousExaminer.Name, previousExaminer.Email, "Examinador Externo", "former", 1));
        var invited = new TccBankingMemberEntity("Examinador", "examiner@example.com", "Examinador Interno", "old", 1)
        {
            UserId = 22,
            TokenExpiryDate = DateTime.UtcNow.AddHours(1)
        };
        tcc.BankingMembers.Add(invited);
        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(profile);
        _emailGateway.Send(Arg.Any<SendEmailDTO>()).Returns(ResultPattern<bool>.SuccessResult(true));
        var dto = new ScheduleTccDTO(null, null, null, 1,
            [new BankingMemberDto(invited.Name, invited.Email, "Examinador Externo")]);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(obsoleteLink, tcc.UserTccs);
        Assert.DoesNotContain(tcc.BankingMembers, member => member.Email == previousExaminer.Email);
        Assert.Contains(invited, tcc.BankingMembers);
        Assert.Null(invited.UserId);
        Assert.Null(invited.TokenExpiryDate);
        Assert.NotEqual("old", invited.AccessToken);
        Assert.Equal(advisor.Id, advisorMember.UserId);
        await _tccGateway.Received(1).Update(tcc);
        await _emailGateway.Received(1).Send(Arg.Is<SendEmailDTO>(email =>
            email.Recipient == invited.Email && email.TypeTemplate == "BANKING-INVITE"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_ShouldReuseAnExistingAccountForAnExternalInvitationWithoutDuplicatingItsLink(bool alreadyLinked)
    {
        var tcc = AdvisorTcc(new TccEntity
        {
            Id = 1,
            TccSchedule = new TccScheduleEntity { ScheduledDate = DateTime.UtcNow.AddDays(3), Location = "Sala 1" }
        });
        tcc.UserTccs.Single().User = new UserEntity { Id = 1, Name = "Orientadora", Email = "advisor@example.com" };
        var profile = new ProfileEntity { Id = 3, Role = "BANKING" };
        var account = new UserEntity { Id = 20, Name = "Conta existente", Email = "external@example.com" };
        if (alreadyLinked)
            tcc.UserTccs.Add(new UserTccEntity { User = account, UserId = account.Id, Profile = profile });
        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _profileGateway.FindByRole("BANKING").Returns(profile);
        _userGateway.FindByEmail(account.Email).Returns(account);
        _emailGateway.Send(Arg.Any<SendEmailDTO>()).Returns(ResultPattern<bool>.SuccessResult(true));
        var dto = new ScheduleTccDTO(null, null, null, 1,
            [new BankingMemberDto("Convidado externo", account.Email, "Examinador Externo")]);

        var result = await _useCase.Execute(dto, 1);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Same(account, Assert.Single(tcc.UserTccs, link => link.Profile.Role == "BANKING" && link.User.Id == account.Id).User);
        Assert.Null(Assert.Single(tcc.BankingMembers, member => member.Email == account.Email).UserId);
        await _tccGateway.Received(1).Update(tcc);
        await _emailGateway.Received(1).Send(Arg.Is<SendEmailDTO>(notice =>
            notice.Recipient == account.Email && notice.TypeTemplate == "BANKING-INVITE"));
    }

    [Fact]
    public async Task Execute_ShouldKeepScheduleAndNotifyOtherMembersWhenAnInternalNoticeFails()
    {
        var tcc = AdvisorTcc(new TccEntity
        {
            Id = 1,
            TccFile = "filled/tcc.pdf",
            TccSchedule = new TccScheduleEntity { Location = "Sala 1" }
        });
        var first = new TccBankingMemberEntity("Primeira examinadora", "first@example.com", "Examinador Interno", "first", 1) { UserId = 20 };
        var second = new TccBankingMemberEntity("Segundo examinador", "second@example.com", "Examinador Interno", "second", 1) { UserId = 21 };
        tcc.BankingMembers = [first, second];
        _tccGateway.FindTccScheduling(1).Returns(tcc);
        _storageGateway.Download("filled/tcc.pdf", false).Returns(Array.Empty<byte>());
        _emailGateway.Send(Arg.Any<SendEmailDTO>()).Returns(ResultPattern<bool>.SuccessResult(true));
        _emailGateway.Send(Arg.Is<SendEmailDTO>(email => email.Recipient == first.Email))
            .Returns(ResultPattern<bool>.FailureResult("Correio indisponível", 503));

        var result = await _useCase.Execute(new ScheduleTccDTO(null, null, "Sala 2", 1), 1);

        Assert.True(result.IsSuccess);
        Assert.Equal("Sala 2", tcc.TccSchedule.Location);
        await _tccGateway.Received(1).Update(tcc);
        await _emailGateway.Received(1).Send(Arg.Is<SendEmailDTO>(email =>
            email.Recipient == second.Email && email.Attachments == null));
    }

    private static TccEntity AdvisorTcc(TccEntity tcc)
    {
        tcc.UserTccs.Add(new UserTccEntity { UserId = 1, Profile = new ProfileEntity { Role = "ADVISOR" } });
        return tcc;
    }
}
