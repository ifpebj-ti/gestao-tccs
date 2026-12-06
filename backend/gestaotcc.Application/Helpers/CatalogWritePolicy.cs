namespace gestaotcc.Application.Helpers;

public static class CatalogWritePolicy
{
    public const int MaxCampiNameLength = 100;
    public const int MaxCityLength = 100;
    public const int MaxCourseNameLength = 50;
    public const int MaxLevelLength = 1000;

    public static bool IsValid(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;
}
