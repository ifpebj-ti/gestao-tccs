using gestaotcc.Domain.Dtos.Semester;
using gestaotcc.WebApi.Validators.Semester;

namespace gestaotcc.Test.Validators;

public class CreateSemesterValidatorTests
{
    private readonly CreateSemesterValidator _validator = new();

    [Fact]
    public async Task Validate_ShouldFail_WhenNameIsEmptyOrTooLong()
    {
        var emptyResult = await _validator.ValidateAsync(new CreateSemesterDTO
        {
            Name = "   ",
            StartDate = new DateTime(2026, 2, 1),
            EndDate = new DateTime(2026, 6, 30),
            IsActive = true
        });
        Assert.False(emptyResult.IsValid);

        var longResult = await _validator.ValidateAsync(new CreateSemesterDTO
        {
            Name = new string('A', 51),
            StartDate = new DateTime(2026, 2, 1),
            EndDate = new DateTime(2026, 6, 30),
            IsActive = true
        });
        Assert.False(longResult.IsValid);
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenDatesAreDefaultOrInverted()
    {
        var defaultDates = await _validator.ValidateAsync(new CreateSemesterDTO
        {
            Name = "2026.1",
            StartDate = default,
            EndDate = default,
            IsActive = true
        });
        Assert.False(defaultDates.IsValid);

        var invertedDates = await _validator.ValidateAsync(new CreateSemesterDTO
        {
            Name = "2026.1",
            StartDate = new DateTime(2026, 7, 1),
            EndDate = new DateTime(2026, 6, 30),
            IsActive = true
        });
        Assert.False(invertedDates.IsValid);
    }

    [Fact]
    public async Task Validate_ShouldPass_WhenPayloadIsValid()
    {
        var result = await _validator.ValidateAsync(new CreateSemesterDTO
        {
            Name = "2026.1",
            StartDate = new DateTime(2026, 2, 1),
            EndDate = new DateTime(2026, 6, 30),
            IsActive = true
        });
        Assert.True(result.IsValid);
    }
}
