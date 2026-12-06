using FluentValidation;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Course;

namespace gestaotcc.WebApi.Validators.Course;

public class CreateCourseValidator : AbstractValidator<CreateCourseDTO>
{
    public CreateCourseValidator()
    {
        RuleFor(data => data.Name).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCourseNameLength);
        RuleFor(data => data.Level).NotEmpty().MaximumLength(CatalogWritePolicy.MaxLevelLength);
        RuleFor(data => data.CampiId).GreaterThan(0);
    }
}

public class UpdateCourseValidator : AbstractValidator<UpdateCourseDTO>
{
    public UpdateCourseValidator()
    {
        RuleFor(data => data.Id).GreaterThan(0);
        RuleFor(data => data.Name).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCourseNameLength);
        RuleFor(data => data.Level).NotEmpty().MaximumLength(CatalogWritePolicy.MaxLevelLength);
    }
}
