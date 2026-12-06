using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.Campi;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Campi;

public class UpdateCampiUseCase(
    ICourseGateway courseGateway, IAppLoggerGateway<UpdateCampiUseCase> logger, IAuditLogger auditLogger)
{
    public async Task<ResultPattern<CampiEntity>> Execute(UpdateCampiDTO dto, AuditActor actor)
    {
        logger.LogInformation("Iniciando a atualização do campus");

        if (dto.Id <= 0 || !CatalogWritePolicy.IsValid(dto.Name, CatalogWritePolicy.MaxCampiNameLength) ||
            !CatalogWritePolicy.IsValid(dto.City, CatalogWritePolicy.MaxCityLength))
            return ResultPattern<CampiEntity>.FailureResult("Dados de campus inválidos.", 400);

        return await courseGateway.AtomicCatalogWrite(async () =>
        {
            var campi = await courseGateway.FindCampiForUpdate(dto.Id);
            if (campi is null)
                return ResultPattern<CampiEntity>.FailureResult("Campus não encontrado.", 404);

            var name = dto.Name.Trim();
            if (await courseGateway.CampiNameExists(name, dto.Id))
                return ResultPattern<CampiEntity>.FailureResult("Já existe um campus com esse nome.", 409);

            var previous = new AuditCatalogState(campi.Name, City: campi.City);
            campi.Update(name, dto.City.Trim());
            var result = await courseGateway.UpdateCampi(campi);
            await auditLogger.LogEventAsync(new AuditEventData("UPDATE_CAMPI",
                actor.Id, result.Id.ToString(), "SUCCESS", actor.CorrelationId, PreviousCatalogState: previous,
                NewCatalogState: new AuditCatalogState(result.Name, City: result.City)));

            logger.LogInformation("Campus atualizado com sucesso");
            return ResultPattern<CampiEntity>.SuccessResult(result);
        });
    }
}
