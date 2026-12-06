using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Campi;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Campi;

public class CreateCampiUseCase(
    ICourseGateway courseGateway, IAppLoggerGateway<CreateCampiUseCase> logger, IAuditLogger auditLogger)
{
    public async Task<ResultPattern<CampiEntity>> Execute(CreateCampiDTO dto, AuditActor actor)
    {
        logger.LogInformation("Iniciando a criação do campus");

        if (!CatalogWritePolicy.IsValid(dto.Name, CatalogWritePolicy.MaxCampiNameLength) ||
            !CatalogWritePolicy.IsValid(dto.City, CatalogWritePolicy.MaxCityLength))
            return ResultPattern<CampiEntity>.FailureResult("Dados de campus inválidos.", 400);

        return await courseGateway.AtomicCatalogWrite(async () =>
        {
            var name = dto.Name.Trim();
            if (await courseGateway.CampiNameExists(name))
                return ResultPattern<CampiEntity>.FailureResult("Já existe um campus com esse nome.", 409);

            var campi = new CampiEntity(0, name, dto.City.Trim(), []);
            var result = await courseGateway.InsertCampi(campi);
            await auditLogger.LogEventAsync(new AuditEventData("CREATE_CAMPI",
                actor.Id, result.Id.ToString(), "SUCCESS", actor.CorrelationId,
                NewCatalogState: new AuditCatalogState(result.Name, City: result.City)));

            logger.LogInformation("Campus criado com sucesso");
            return ResultPattern<CampiEntity>.SuccessResult(result);
        });
    }
}
