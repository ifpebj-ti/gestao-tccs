using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Campi;

public class DeleteCampiUseCase(ICourseGateway courseGateway, IAppLoggerGateway<DeleteCampiUseCase> logger)
{
    public async Task<ResultPattern<bool>> Execute(long id)
    {
        logger.LogInformation("Iniciando a deleção do campus");

        gestaotcc.Domain.Entities.Campi.CampiEntity? campi;
        try
        {
            campi = await courseGateway.FindCampiById(id);
        }
        catch (Exception)
        {
            campi = null;
        }

        if (campi == null)
        {
            return ResultPattern<bool>.FailureResult("Campus não encontrado.", 404);
        }

        if (await courseGateway.HasCampiDependents(id))
        {
            logger.LogWarning("Exclusão de campus {CampiId} bloqueada pois existem registros vinculados.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o campus pois existem cursos ou usuários vinculados a ele.", 409);
        }

        await courseGateway.DeleteCampi(id);

        logger.LogInformation("Campus deletado com sucesso");
        return ResultPattern<bool>.SuccessResult(true);
    }
}
