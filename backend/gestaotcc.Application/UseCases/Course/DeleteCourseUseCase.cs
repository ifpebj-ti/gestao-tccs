using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Course;

public class DeleteCourseUseCase(ICourseGateway courseGateway, IAppLoggerGateway<DeleteCourseUseCase> logger)
{
    public async Task<ResultPattern<bool>> Execute(long id)
    {
        logger.LogInformation("Iniciando a deleção do curso");

        gestaotcc.Domain.Entities.Course.CourseEntity? course;
        try
        {
            course = await courseGateway.FindCourseById(id);
        }
        catch (Exception)
        {
            course = null;
        }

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

        await courseGateway.DeleteCourse(id);

        logger.LogInformation("Curso deletado com sucesso");
        return ResultPattern<bool>.SuccessResult(true);
    }
}
