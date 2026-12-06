using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Entities.TccInvite;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Tcc;

public class VerifyCodeInviteTccUseCase(IUserGateway userGateway, ITccGateway tccGateway, IAppLoggerGateway<VerifyCodeInviteTccUseCase> logger)
{
    public async Task<ResultPattern<TccInviteEntity>> Execute(VerifyCodeInviteTccDTO data)
    {
        logger.LogInformation("Iniciando verificação de código de convite para o e-mail: {UserEmail}", data.UserEmail);
        logger.LogDebug("Verificando código de convite.");

        var user = await userGateway.FindByEmail(data.UserEmail);

        if (user is not null)
        {
            logger.LogWarning("Falha na verificação para {UserEmail}: um usuário com este e-mail já existe.", data.UserEmail);
            return ResultPattern<TccInviteEntity>.FailureResult("Erro ao verificar código", 404);
        }

        var tccInvite = await tccGateway.FindInviteTccByEmail(data.UserEmail);

        if (tccInvite is null)
        {
            logger.LogWarning("Falha na verificação para {UserEmail}: convite não encontrado.", data.UserEmail);
            return ResultPattern<TccInviteEntity>.FailureResult("Convite não encontrado para o e-mail informado.", 404);
        }

        logger.LogDebug("Convite encontrado para {UserEmail}: TccInviteId {TccInviteId}", data.UserEmail, tccInvite.Id);
        
        if (!tccInvite.IsValidCode)
        {
            logger.LogWarning("Falha na verificação para {UserEmail}: o código de convite não é mais válido (TccInviteId: {TccInviteId}).", data.UserEmail, tccInvite.Id);
            return ResultPattern<TccInviteEntity>.FailureResult("Código de convite inválido ou já utilizado.", 409);
        }

        if (tccInvite.ExpirationDate < DateTime.UtcNow)
        {
            logger.LogWarning("Falha na verificação para {UserEmail}: o código de convite expirou em {ExpirationDate} (TccInviteId: {TccInviteId}).", data.UserEmail, tccInvite.ExpirationDate, tccInvite.Id);
            return ResultPattern<TccInviteEntity>.FailureResult("Código de convite expirado. Solicite o reenvio ao seu orientador.", 409);
        }

        if (tccInvite.Code != data.Code)
        {
            logger.LogWarning("Falha na verificação para {UserEmail}: o código de convite fornecido é inválido (TccInviteId: {TccInviteId}).", data.UserEmail, tccInvite.Id);
            return ResultPattern<TccInviteEntity>.FailureResult("Código de convite inválido.", 409);
        }
        
        logger.LogInformation("Código de convite verificado com sucesso para {UserEmail}. Invalidando o código...", data.UserEmail);
        tccInvite.IsValidCode = false;

        await tccGateway.UpdateTccInvite(tccInvite);
        logger.LogInformation("Código invalidado e salvo no banco de dados para TccInviteId: {TccInviteId}", tccInvite.Id);
        
        return ResultPattern<TccInviteEntity>.SuccessResult(tccInvite);
    }
}
