using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Semester;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.Helpers;

internal static class SemesterPolicy
{
    public const int MaxNameLength = 50;

    public static async Task<ResultPattern<SemesterEntity>?> ValidateAsync(
        ISemesterGateway semesterGateway,
        CreateSemesterDTO dto,
        long? excludingId = null)
    {
        var normalizedName = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return ResultPattern<SemesterEntity>.FailureResult("O nome do semestre é obrigatório.", 400);
        }

        if (normalizedName.Length > MaxNameLength)
        {
            return ResultPattern<SemesterEntity>.FailureResult(
                $"O nome do semestre deve ter no máximo {MaxNameLength} caracteres.", 400);
        }

        if (dto.StartDate == default || dto.EndDate == default)
        {
            return ResultPattern<SemesterEntity>.FailureResult(
                "As datas de início e término do semestre são obrigatórias.", 400);
        }

        if (dto.EndDate <= dto.StartDate)
        {
            return ResultPattern<SemesterEntity>.FailureResult(
                "A data de término deve ser posterior à data de início.", 400);
        }

        var existingSemesters = await semesterGateway.FindAll() ?? [];
        if (existingSemesters.Any(s =>
                s.Id != excludingId &&
                string.Equals(s.Name.Trim(), normalizedName, StringComparison.OrdinalIgnoreCase)))
        {
            return ResultPattern<SemesterEntity>.FailureResult(
                "Já existe um semestre cadastrado com este nome.", 409);
        }

        if (dto.IsActive)
        {
            var activeSemesters = await semesterGateway.FindActive() ?? [];
            if (activeSemesters.Any(s => s.Id != excludingId))
            {
                return ResultPattern<SemesterEntity>.FailureResult(
                    "Já existe um semestre ativo. Desative o semestre atual antes de ativar outro.", 409);
            }
        }

        return null;
    }
}
