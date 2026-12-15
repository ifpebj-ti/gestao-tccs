using gestaotcc.Application.Factories;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.DocumentType;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccInvite;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;
using gestaotcc.Domain.Enums;

namespace gestaotcc.Test.Factories;

public class TccFactoryCoverageTests
{
    [Fact]
    public void CreateTcc_FiltersAdvisorChangeAnnexesAndCreatesDocumentsBySignatureMode()
    {
        var advisorProfile = new ProfileEntity { Id = 1, Role = RoleType.ADVISOR.ToString() };
        var studentProfile = new ProfileEntity { Id = 2, Role = RoleType.STUDENT.ToString() };
        var bankingProfile = new ProfileEntity { Id = 3, Role = RoleType.BANKING.ToString() };
        var advisor = new UserEntity
        {
            Id = 10, Name = "Orientador", Email = "orientador@example.com", Profile = [advisorProfile]
        };
        var student = new UserEntity
        {
            Id = 20, Name = "Aluna", Email = "aluna@example.com", Profile = [studentProfile]
        };
        DocumentTypeEntity Type(long id, string? name, string method, params ProfileEntity[] profiles) => new()
        {
            Id = id, Name = name!, MethodSignature = method, Profiles = profiles
        };
        var types = new List<DocumentTypeEntity>
        {
            Type(2, "anexo v - troca", "ONLY_DOCS", advisorProfile),
            Type(3, "Anexo IX - afastamento", "ONLY_DOCS", advisorProfile),
            Type(4, "Compartilhado", "ONLY_DOCS", advisorProfile, studentProfile),
            Type(5, "Individual", "ONLY_DOCS", advisorProfile),
            Type(6, "Sem usuário", "ONLY_DOCS", bankingProfile),
            Type(7, "Misto", "NOT_ONLY_DOCS", advisorProfile, studentProfile),
            Type(8, "Aluno", "NOT_ONLY_DOCS", studentProfile),
            Type(9, "Orientador", "NOT_ONLY_DOCS", advisorProfile)
        };

        var tcc = TccFactory.CreateTcc(
            new CreateTccDTO([], "TCC teste", "Resumo", advisor.Id),
            [advisor, student],
            [],
            types,
            campiId: 1,
            semesterId: null);

        Assert.Equal(StepTccType.START_AND_ORGANIZATION.ToString(), tcc.Step);
        Assert.Equal(5, tcc.Documents.Count);
        Assert.Contains(tcc.Documents, document => document.DocumentType.Id == 4 && document.User is null);
        Assert.Contains(tcc.Documents, document => document.DocumentType.Id == 5 && document.User?.Id == advisor.Id);
        Assert.Contains(tcc.Documents, document => document.DocumentType.Id == 7 && document.User?.Id == student.Id);
        Assert.Contains(tcc.Documents, document => document.DocumentType.Id == 8 && document.User?.Id == student.Id);
        Assert.Contains(tcc.Documents, document => document.DocumentType.Id == 9 && document.User?.Id == advisor.Id);
        Assert.Equal(advisorProfile, Assert.Single(tcc.UserTccs, link => link.User.Id == advisor.Id).Profile);
        Assert.Equal(studentProfile, Assert.Single(tcc.UserTccs, link => link.User.Id == student.Id).Profile);
    }

    [Fact]
    public void CreateTcc_InvitesStudentsAndStartsAtProposalRegistration()
    {
        var advisorProfile = new ProfileEntity { Id = 1, Role = RoleType.ADVISOR.ToString() };
        var advisor = new UserEntity { Id = 1, Name = "Orientador", Profile = [advisorProfile] };

        var tcc = TccFactory.CreateTcc(
            new CreateTccDTO([], "TCC", null, advisor.Id),
            [advisor],
            [new StudentsToCreateTccDTO("convidada@example.com", 12)],
            [],
            campiId: 3,
            semesterId: 4);

        Assert.Equal(StepTccType.PROPOSAL_REGISTRATION.ToString(), tcc.Step);
        Assert.Single(tcc.TccInvites);
        Assert.Equal(4, tcc.SemesterId);
    }

    [Fact]
    public void UpdateUsersTccToCreateUserAddsOnlyOnceAndInvalidatesMatchingInvite()
    {
        var tcc = new TccEntity
        {
            TccInvites = [new TccInviteEntity { Email = "new@example.com", IsValidCode = true }],
            UserTccs = []
        };
        var user = new UserEntity { Id = 7, Email = "new@example.com" };
        var profile = new ProfileEntity { Id = 2, Role = "STUDENT" };

        TccFactory.UpdateUsersTccToCreateUser(tcc, user, profile);

        Assert.Single(tcc.UserTccs);
        Assert.False(tcc.TccInvites.Single().IsValidCode);
    }

    [Fact]
    public void UpdateUsersTccToCreateBankingMatchesPersistedUsersAndNewUsersByTheirIdentity()
    {
        var profile = new ProfileEntity { Id = 2, Role = "BANKING" };
        var savedUser = new UserEntity { Id = 7, Email = "bank@example.com" };
        var newUser = new UserEntity { Id = 0, Email = "bank@example.com" };
        var otherUser = new UserEntity { Id = 8, Email = "other@example.com" };
        var tcc = new TccEntity
        {
            UserTccs = [new UserTccEntity { User = savedUser, UserId = savedUser.Id, Profile = profile }]
        };

        TccFactory.UpdateUsersTccToCreateBanking(tcc, savedUser, profile);
        TccFactory.UpdateUsersTccToCreateBanking(tcc, newUser, profile);
        TccFactory.UpdateUsersTccToCreateBanking(tcc, otherUser, profile);

        Assert.Equal(2, tcc.UserTccs.Count);
        Assert.Contains(tcc.UserTccs, link => link.User.Email == otherUser.Email);
    }

    [Fact]
    public void CreateFindAllTccDTO_UsesInvitesWhenThereAreNoRegisteredStudents()
    {
        var tcc = new TccEntity
        {
            Id = 5,
            UserTccs = [],
            TccInvites = [new TccInviteEntity { Email = "invite@example.com" }]
        };

        var result = TccFactory.CreateFindAllTccByStatusOrUserIdDTO(tcc);

        Assert.Equal(["invite@example.com"], result.StudanteNames);
        Assert.Null(result.AdvisorUserId);
        Assert.False(result.HasSchedule);
    }
}
