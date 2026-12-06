using FluentValidation;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Campi;

namespace gestaotcc.WebApi.Validators.Campi;

public class CreateCampiValidator : AbstractValidator<CreateCampiDTO>
{
    public CreateCampiValidator()
    {
        RuleFor(data => data.Name).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCampiNameLength);
        RuleFor(data => data.City).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCityLength);
    }
}

public class UpdateCampiValidator : AbstractValidator<UpdateCampiDTO>
{
    public UpdateCampiValidator()
    {
        RuleFor(data => data.Id).GreaterThan(0);
        RuleFor(data => data.Name).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCampiNameLength);
        RuleFor(data => data.City).NotEmpty().MaximumLength(CatalogWritePolicy.MaxCityLength);
    }
}
