using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Course;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Course;

public class CreateCourseUseCase(
    ICourseGateway courseGateway, IAppLoggerGateway<CreateCourseUseCase> logger, IAuditLogger auditLogger)
{
    public async Task<ResultPattern<CourseEntity>> Execute(CreateCourseDTO dto, AuditActor actor)
    {
        logger.LogInformation("Iniciando a criação do curso");

        if (!CatalogWritePolicy.IsValid(dto.Name, CatalogWritePolicy.MaxCourseNameLength) ||
            !CatalogWritePolicy.IsValid(dto.Level, CatalogWritePolicy.MaxLevelLength) || dto.CampiId <= 0)
            return ResultPattern<CourseEntity>.FailureResult("Dados de curso inválidos.", 400);

        return await courseGateway.AtomicCatalogWrite(async () =>
        {
            if (await courseGateway.FindCampiForUpdate(dto.CampiId) is null)
                return ResultPattern<CourseEntity>.FailureResult("Campus não encontrado.", 404);

            var name = dto.Name.Trim();
            if (await courseGateway.CourseNameExists(name, dto.CampiId))
                return ResultPattern<CourseEntity>.FailureResult("Já existe um curso com esse nome.", 409);

            var course = new CourseEntity(0, name, dto.Level.Trim());
            var result = await courseGateway.InsertCourse(course, dto.CampiId);
            await auditLogger.LogEventAsync(new AuditEventData("CREATE_COURSE",
                actor.Id, result.Id.ToString(), "SUCCESS", actor.CorrelationId,
                NewCatalogState: new AuditCatalogState(result.Name, Level: result.Level, CampiId: dto.CampiId)));

            logger.LogInformation("Curso criado com sucesso");
            return ResultPattern<CourseEntity>.SuccessResult(result);
        });
    }
}
