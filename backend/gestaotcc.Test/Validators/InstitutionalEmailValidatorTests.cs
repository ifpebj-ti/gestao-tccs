using FluentAssertions;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Dtos.User;
using gestaotcc.Domain.Enums;
using gestaotcc.WebApi.Validators.Tcc;
using gestaotcc.WebApi.Validators.User;
using Xunit;

namespace gestaotcc.Test.Validators;

public class InstitutionalEmailValidatorTests
{
    [Theory]
    [InlineData("servidor@ifpe.edu.br")]
    [InlineData("  SERVIDOR@IFPE.EDU.BR  ")]
    [InlineData("aluna@discente.ifpe.edu.br")]
    [InlineData("coord@belojardim.ifpe.edu.br")]
    [InlineData("docente@sub.campus.ifpe.edu.br")]
    public void InstitutionalEmailPolicy_ShouldAcceptApexAndValidSubdomains(string email)
    {
        InstitutionalEmailPolicy.IsValidInstitutionalEmail(email).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("usuario@evilifpe.edu.br")]
    [InlineData("usuario@.ifpe.edu.br")]
    [InlineData("usuario@ifpe.edu.br.evil.com")]
    [InlineData("usuario@gmail.com")]
    [InlineData("usuario@-campus.ifpe.edu.br")]
    [InlineData("com espaco@ifpe.edu.br")]
    public void InstitutionalEmailPolicy_ShouldRejectInvalidOrSpoofedDomains(string? email)
    {
        InstitutionalEmailPolicy.IsValidInstitutionalEmail(email).Should().BeFalse();
    }

    [Theory]
    [InlineData("docente@ifpe.edu.br", true)]
    [InlineData("aluna@discente.ifpe.edu.br", true)]
    [InlineData("atacante@evilifpe.edu.br", false)]
    [InlineData("externo@gmail.com", false)]
    public void CreateAndUpdateValidators_ShouldEnforceInstitutionalDomain(string email, bool expectedValid)
    {
        var createDto = new CreateUserDTO("Pessoa Teste", email, "2026001", "123.456.789-09", "12345",
            ["ADVISOR"], "81999991234", null, ShiftType.MORNING, "Mestre", 1, 1);
        var updateDto = new UpdateUserDTO(1, "Pessoa Teste", email, "2026001", "123.456.789-09", "12345",
            "81999991234", null, ShiftType.MORNING, "Mestre", ["ADVISOR"], "ACTIVE", 1, 1);

        new CreateUserValidator().Validate(createDto).IsValid.Should().Be(expectedValid);
        new UpdateUserValidator().Validate(updateDto).IsValid.Should().Be(expectedValid);
    }

    [Fact]
    public void CreateAndUpdateValidators_ShouldAllowExternalEmailForBankingProfile()
    {
        var createDto = new CreateUserDTO("Banca Externa", "convidado@gmail.com", null, "123.456.789-09", null,
            ["BANKING"], "81999991234", null, null, null, 1, 1);
        var updateDto = new UpdateUserDTO(1, "Banca Externa", "convidado@gmail.com", null, "123.456.789-09", null,
            "81999991234", null, null, null, ["BANKING"], "ACTIVE", 1, 1);

        new CreateUserValidator().Validate(createDto).IsValid.Should().BeTrue();
        new UpdateUserValidator().Validate(updateDto).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("estudante@ifpe.edu.br", true)]
    [InlineData("estudante@discente.ifpe.edu.br", true)]
    [InlineData("estudante@evilifpe.edu.br", false)]
    public void AutoRegisterAndInviteValidators_ShouldEnforceInstitutionalDomain(string email, bool expectedValid)
    {
        var autoRegisterDto = new AutoRegisterDTO("Estudante Teste", email, "2026001", "123.456.789-09",
            "81999991234", "2026.1", ShiftType.MORNING);
        var sendCodeDto = new SendStudentVerificationCodeDTO(email);
        var verifyCodeDto = new VerifyCodeInviteTccDTO(email, "ABC123");

        new AutoRegisterValidator().Validate(autoRegisterDto).IsValid.Should().Be(expectedValid);
        new SendStudentVerificationCodeValidator().Validate(sendCodeDto).IsValid.Should().Be(expectedValid);
        new VerifyCodeInviteValidator().Validate(verifyCodeDto).IsValid.Should().Be(expectedValid);
    }
}
