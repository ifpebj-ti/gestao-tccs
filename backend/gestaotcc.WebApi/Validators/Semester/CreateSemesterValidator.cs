using FluentValidation;
using gestaotcc.Domain.Dtos.Semester;

namespace gestaotcc.WebApi.Validators.Semester;

public class CreateSemesterValidator : AbstractValidator<CreateSemesterDTO>
{
    public CreateSemesterValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("O nome do semestre é obrigatório.")
            .Must(name => name == null || name.Trim().Length <= 50)
            .WithMessage("O nome do semestre deve ter no máximo 50 caracteres.");

        RuleFor(x => x.StartDate)
            .Must(date => date != default)
            .WithMessage("A data de início do semestre é obrigatória.");

        RuleFor(x => x.EndDate)
            .Must(date => date != default)
            .WithMessage("A data de término do semestre é obrigatória.")
            .GreaterThan(x => x.StartDate)
            .When(x => x.StartDate != default && x.EndDate != default)
            .WithMessage("A data de término deve ser posterior à data de início.");
    }
}
