using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Course;

public class DeleteCourseUseCase(ICourseGateway courseGateway, IAppLoggerGateway<DeleteCourseUseCase> logger)
{
    public Task<ResultPattern<bool>> Execute(long id) =>
        courseGateway.AtomicCatalogWrite(() => ExecuteWithinTransaction(id));

    private async Task<ResultPattern<bool>> ExecuteWithinTransaction(long id)
    {
        logger.LogInformation("Iniciando a deleção do curso");

        var course = await courseGateway.FindCourseForUpdate(id);

        if (course == null)
        {
            return ResultPattern<bool>.FailureResult("Curso não encontrado.", 404);
        }

        if (await courseGateway.HasCourseDependents(id))
        {
            logger.LogWarning("Exclusão de curso {CourseId} bloqueada pois existem registros vinculados.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o curso pois existem usuários vinculados a ele.", 409);
        }

        try
        {
            await courseGateway.DeleteCourse(id);
        }
        catch (RecordHasDependentsException)
        {
            logger.LogWarning("Exclusão de curso {CourseId} bloqueada por vínculo concorrente.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o curso pois existem usuários vinculados a ele.", 409);
        }

        logger.LogInformation("Curso deletado com sucesso");
        return ResultPattern<bool>.SuccessResult(true);
    }
}
