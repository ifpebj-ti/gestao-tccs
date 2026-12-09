using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Semester;

public class DeleteSemesterUseCase(ISemesterGateway semesterGateway, IAppLoggerGateway<DeleteSemesterUseCase> logger)
{
    public async Task<ResultPattern<bool>> Execute(long id)
    {
        logger.LogInformation($"Iniciando exclusão do semestre {id}");

        var semester = await semesterGateway.FindById(id);
        if (semester == null)
        {
            return ResultPattern<bool>.FailureResult("Semestre não encontrado.", 404);
        }

        if (await semesterGateway.HasDependents(id))
        {
            logger.LogWarning("Exclusão de semestre {SemesterId} bloqueada pois existem TCCs vinculados.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o semestre pois existem TCCs vinculados a ele.", 409);
        }

        try
        {
            await semesterGateway.Delete(id);
        }
        catch (RecordHasDependentsException)
        {
            logger.LogWarning("Exclusão de semestre {SemesterId} bloqueada por vínculo concorrente.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o semestre pois existem TCCs vinculados a ele.", 409);
        }

        logger.LogInformation("Semestre excluído com sucesso");
        return ResultPattern<bool>.SuccessResult(true);
    }
}
