using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Course;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Course;

public class UpdateCourseUseCase(
    ICourseGateway courseGateway, IAppLoggerGateway<UpdateCourseUseCase> logger, IAuditLogger auditLogger)
{
    public async Task<ResultPattern<CourseEntity>> Execute(UpdateCourseDTO dto, AuditActor actor)
    {
        logger.LogInformation("Iniciando a atualização do curso");

        if (dto.Id <= 0 || !CatalogWritePolicy.IsValid(dto.Name, CatalogWritePolicy.MaxCourseNameLength) ||
            !CatalogWritePolicy.IsValid(dto.Level, CatalogWritePolicy.MaxLevelLength))
            return ResultPattern<CourseEntity>.FailureResult("Dados de curso inválidos.", 400);

        return await courseGateway.AtomicCatalogWrite(async () =>
        {
            var course = await courseGateway.FindCourseForUpdate(dto.Id);
            if (course is null)
                return ResultPattern<CourseEntity>.FailureResult("Curso não encontrado.", 404);

            var name = dto.Name.Trim();
            if (await courseGateway.CourseNameExistsForUpdate(name, dto.Id))
                return ResultPattern<CourseEntity>.FailureResult("Já existe um curso com esse nome.", 409);

            var previous = new AuditCatalogState(course.Name, Level: course.Level);
            course.Update(name, dto.Level.Trim());
            var result = await courseGateway.UpdateCourse(course);
            await auditLogger.LogEventAsync(new AuditEventData("UPDATE_COURSE",
                actor.Id, result.Id.ToString(), "SUCCESS", actor.CorrelationId, PreviousCatalogState: previous,
                NewCatalogState: new AuditCatalogState(result.Name, Level: result.Level)));

            logger.LogInformation("Curso atualizado com sucesso");
            return ResultPattern<CourseEntity>.SuccessResult(result);
        });
    }
}
