using gestaotcc.Application.Factories;
using gestaotcc.Domain.Entities.CampiCourse;
using gestaotcc.Domain.Entities.Profile;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccBankingMember;
using gestaotcc.Domain.Entities.TccCancellation;
using gestaotcc.Domain.Entities.TccSchedule;
using gestaotcc.Domain.Entities.TccInvite;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Domain.Entities.UserTcc;

namespace gestaotcc.Test.Factories;

public class TccInfoFactoryCoverageTests
{
    [Fact]
    public void CreateFindTccDTO_ProjectsScopedStudentsInvitationsBankingAndSchedule()
    {
        var studentProfile = new ProfileEntity { Id = 1, Role = "STUDENT" };
        var advisorProfile = new ProfileEntity { Id = 2, Role = "ADVISOR" };
        var course = new CampiCourseEntity
        {
            Course = new gestaotcc.Domain.Entities.Course.CourseEntity { Name = "Engenharia" }
        };
        var student = new UserEntity
        {
            Id = 10, Name = "Aluna", Email = "aluna@example.com", Registration = "123",
            CPF = "12345678901", CampiCourseId = 22, CampiCourse = course
        };
        var advisor = new UserEntity { Id = 20, Name = "Orientador", Email = "orientador@example.com" };
        var requester = new UserEntity
        {
            Id = 30, CampiCourseId = 22,
            Profile = [new ProfileEntity { Role = "COORDINATOR" }]
        };
        var tcc = new TccEntity
        {
            Title = null,
            Summary = null,
            Status = "IN_PROGRESS",
            Step = "DEVELOPMENT_AND_MONITORING",
            UserTccs =
            [
                new UserTccEntity { User = student, UserId = student.Id, Profile = studentProfile },
                new UserTccEntity { User = advisor, UserId = advisor.Id, Profile = advisorProfile }
            ],
            TccInvites =
            [
                new TccInviteEntity { Email = "ALUNA@example.com", IsValidCode = true },
                new TccInviteEntity { Email = "convidada@example.com", IsValidCode = true },
                new TccInviteEntity { Email = "invalida@example.com", IsValidCode = false }
            ],
            BankingMembers =
            [
                new TccBankingMemberEntity("Membro direto", "direto@example.com", "Examinador", "token", 1)
                    { UserId = 99, Grade = 8 },
                new TccBankingMemberEntity("Orientador", "ORIENTADOR@example.com", "Examinador", "token", 1)
                    { Grade = 6 },
                new TccBankingMemberEntity("Convidado", "ausente@example.com", "Examinador", "token", 1)
            ],
            TccSchedule = new TccScheduleEntity(1, new DateTime(2026, 12, 10, 14, 30, 0), "Sala 2", 1),
            Semester = new SemesterEntity { Name = "2026.2" },
            TccCancellation = new TccCancellationEntity(1, "Motivo", "PENDING", 1),
            ParticipantInvitations = [new ProposalParticipantEntity { Status = "PENDING" }]
        };

        var result = TccInfoFactory.CreateFindTccDTO(tcc, requester);

        Assert.Equal(string.Empty, result.InfoTcc.Title);
        Assert.Equal(string.Empty, result.InfoTcc.Summary);
        Assert.Equal("12345678901", Assert.Single(result.InfoStudent, studentInfo => studentInfo.Name == "Aluna").CPF);
        var invited = Assert.Single(result.InfoStudent, studentInfo => studentInfo.Email == "convidada@example.com");
        Assert.Equal(string.Empty, invited.Name);
        Assert.DoesNotContain(result.InfoStudent, studentInfo => studentInfo.Email == "invalida@example.com");
        Assert.Equal("Engenharia", Assert.Single(result.InfoStudent, studentInfo => studentInfo.Name == "Aluna").Course);
        Assert.Equal(3, result.InfoBanking.Members.Count);
        Assert.Equal(99, result.InfoBanking.Members[0].UserId);
        Assert.Equal(20, result.InfoBanking.Members[1].UserId);
        Assert.Null(result.InfoBanking.Members[2].UserId);
        Assert.Equal(7.00m, result.InfoTcc.FinalGrade);
        Assert.Equal("Aprovado", result.InfoTcc.FinalOpinion);
        Assert.Equal(new DateOnly(2026, 12, 10), result.InfoTcc.PresentationDate);
        Assert.Equal(new TimeOnly(14, 30), result.InfoTcc.PresentationTime);
        Assert.Equal("2026.2", result.InfoTcc.SemesterName);
        Assert.Equal(1, result.InfoTcc.PendingParticipantCount);
        Assert.True(result.CancellationRequest);
    }

    [Fact]
    public void CreateFindTccDTO_HidesOtherStudentsCpfAndHandlesMissingOptionalData()
    {
        var studentProfile = new ProfileEntity { Id = 1, Role = "STUDENT" };
        var advisorProfile = new ProfileEntity { Id = 2, Role = "ADVISOR" };
        var student = new UserEntity { Id = 10, Name = "Aluna", Email = "aluna@example.com", CPF = "12345678901" };
        var advisor = new UserEntity { Id = 20, Name = "Orientador", Email = "orientador@example.com" };
        var tcc = new TccEntity
        {
            Status = "IN_PROGRESS",
            UserTccs =
            [
                new UserTccEntity { User = student, UserId = student.Id, Profile = studentProfile },
                new UserTccEntity { User = advisor, UserId = advisor.Id, Profile = advisorProfile }
            ],
            BankingMembers = null!
        };

        var result = TccInfoFactory.CreateFindTccDTO(tcc, new UserEntity
        {
            Id = 30,
            Profile = [new ProfileEntity { Role = "STUDENT" }]
        });

        Assert.Null(Assert.Single(result.InfoStudent).CPF);
        Assert.Empty(result.InfoBanking.Members);
        Assert.Null(result.InfoTcc.FinalGrade);
        Assert.Null(result.InfoTcc.FinalOpinion);
        Assert.Null(result.InfoTcc.PresentationDate);
        Assert.Null(result.InfoTcc.PresentationTime);
        Assert.Null(result.InfoTcc.SemesterName);
        Assert.Equal(string.Empty, result.InfoTcc.PresentationLocation);
        Assert.False(result.CancellationRequest);
    }
}
