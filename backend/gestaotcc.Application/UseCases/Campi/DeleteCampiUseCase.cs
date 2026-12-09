using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Campi;

public class DeleteCampiUseCase(ICourseGateway courseGateway, IAppLoggerGateway<DeleteCampiUseCase> logger)
{
    public Task<ResultPattern<bool>> Execute(long id) =>
        courseGateway.AtomicCatalogWrite(() => ExecuteWithinTransaction(id));

    private async Task<ResultPattern<bool>> ExecuteWithinTransaction(long id)
    {
        logger.LogInformation("Iniciando a deleção do campus");

        var campi = await courseGateway.FindCampiForUpdate(id);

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

        try
        {
            await courseGateway.DeleteCampi(id);
        }
        catch (RecordHasDependentsException)
        {
            logger.LogWarning("Exclusão de campus {CampiId} bloqueada por vínculo concorrente.", id);
            return ResultPattern<bool>.FailureResult(
                "Não é possível excluir o campus pois existem cursos ou usuários vinculados a ele.", 409);
        }

        logger.LogInformation("Campus deletado com sucesso");
        return ResultPattern<bool>.SuccessResult(true);
    }
}
