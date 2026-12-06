using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Tcc;

public class AdvanceTccDevelopmentUseCase(ITccGateway tccGateway, IDocumentTypeGateway documentTypeGateway)
{
    public async Task<ResultPattern<bool>> Execute(long tccId, long userId)
    {
        var tcc = await tccGateway.FindTccWorkflow(tccId, userId);
        if (tcc is null || !TccAdvisorAuthorization.IsAdvisorOf(tcc, userId))
            return ResultPattern<bool>.FailureResult("TCC não encontrado.", 404);

        if (tcc.Status == nameof(StatusTccType.IN_PROGRESS) && tcc.Step == nameof(StepTccType.PREPARATION_FOR_PRESENTATION))
            return ResultPattern<bool>.SuccessResult(true);

        if (!DevelopmentWorkflowPolicy.CanAdvance(tcc, await documentTypeGateway.FindAll()))
            return ResultPattern<bool>.FailureResult("A etapa ainda não pode avançar.", 409);

        return await tccGateway.TryAdvanceDevelopment(tccId, userId)
            ? ResultPattern<bool>.SuccessResult(true)
            : ResultPattern<bool>.FailureResult("O fluxo do TCC mudou. Atualize a página e tente novamente.", 409);
    }
}
