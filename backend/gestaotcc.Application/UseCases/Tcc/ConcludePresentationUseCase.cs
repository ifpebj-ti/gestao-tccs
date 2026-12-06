using gestaotcc.Application.Factories;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Entities.TccBankingMember;
using gestaotcc.Domain.Enums;
using gestaotcc.Domain.Errors;

namespace gestaotcc.Application.UseCases.Tcc;

public class ConcludePresentationUseCase(
    ITccGateway tccGateway,
    IProfileGateway profileGateway,
    IEmailGateway emailGateway,
    IAppLoggerGateway<ConcludePresentationUseCase> logger,
    IProposalGateway proposals)
{
    private static readonly TimeZoneInfo DefenseTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Recife");

    public async Task<ResultPattern<string>> Execute(long tccId, long currentUserId)
    {
        ResultPattern<TccEntity> completion;
        try
        {
            completion = await proposals.Atomic(() => OpenEvaluation(tccId, currentUserId));
        }
        catch (Exception error)
        {
            logger.LogError(error, "Erro ao concluir a defesa do TCC {TccId}.", tccId);
            return ResultPattern<string>.FailureResult("Erro ao concluir a apresentação do TCC.", 500);
        }

        if (completion.IsFailure)
            return ResultPattern<string>.FailureResult(completion.Message, completion.ErrorDetails?.Status ?? 500);

        await NotifyExaminers(completion.Data);
        return ResultPattern<string>.SuccessResult(string.Empty);
    }

    private async Task<ResultPattern<TccEntity>> OpenEvaluation(long tccId, long currentUserId)
    {
        var tcc = await tccGateway.FindTccScheduling(tccId);
        if (tcc is null)
            return ResultPattern<TccEntity>.FailureResult("TCC não encontrado.", 404);

        if (!TccAdvisorAuthorization.IsAdvisorOf(tcc, currentUserId))
            return ResultPattern<TccEntity>.FailureResult("Somente o orientador deste TCC pode gerenciar a banca.", 403);

        if (tcc.Status == nameof(StatusTccType.COMPLETED))
            return ResultPattern<TccEntity>.FailureResult("A apresentação deste TCC já foi concluída.", 400);

        var now = DateTime.UtcNow;
        // Existing schedules store the campus wall clock with a UTC label.
        var campusTime = TimeZoneInfo.ConvertTimeFromUtc(now, DefenseTimeZone);
        if (tcc.Status != nameof(StatusTccType.IN_PROGRESS) ||
            tcc.Step != nameof(StepTccType.PRESENTATION_AND_EVALUATION) ||
            tcc.TccSchedule is not { } schedule || schedule.ScheduledDate > campusTime || tcc.BankingMembers.Count == 0)
            return ResultPattern<TccEntity>.FailureResult("A defesa precisa estar na etapa de apresentação, com banca e horário de início alcançado.", 409);

        if (tcc.BankingMembers.Any(member => member.TokenExpiryDate.HasValue || member.Grade.HasValue))
            return ResultPattern<TccEntity>.FailureResult("A avaliação da defesa já foi aberta.", 409);

        var advisor = tcc.UserTccs.First(link => link.UserId == currentUserId && link.Profile.Role == nameof(RoleType.ADVISOR)).User;
        var advisorMember = tcc.BankingMembers.FirstOrDefault(member => member.Email.Equals(advisor.Email, StringComparison.OrdinalIgnoreCase));
        if (advisorMember is null)
        {
            advisorMember = new TccBankingMemberEntity(advisor.Name, advisor.Email, "Orientador(a)", string.Empty, tcc.Id);
            tcc.BankingMembers.Add(advisorMember);
        }
        advisorMember.UserId = advisor.Id;

        var bankingProfile = await profileGateway.FindByRole(nameof(RoleType.BANKING));
        if (bankingProfile is not null)
            TccFactory.UpdateUsersTccToCreateBanking(tcc, advisor, bankingProfile);

        foreach (var member in tcc.BankingMembers)
        {
            member.TokenExpiryDate = now.AddHours(1);
            member.AccessToken = member.UserId.HasValue ? string.Empty : Guid.NewGuid().ToString("N");
        }

        await tccGateway.Update(tcc);
        return ResultPattern<TccEntity>.SuccessResult(tcc);
    }

    private async Task NotifyExaminers(TccEntity tcc)
    {
        foreach (var member in tcc.BankingMembers.DistinctBy(member => member.Email, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var notice = member.UserId.HasValue
                    ? EmailFactory.CreateInternalBankingEvaluationNotice(member.Name, member.Email, tcc)
                    : new SendEmailDTO(string.Empty, "Avaliação do TCC - Lançamento de Notas", member.Email, "BANKING-EVALUATION",
                        new Dictionary<string, object>
                        {
                            ["username"] = member.Name,
                            ["titulo_tcc"] = tcc.Title ?? "TCC",
                            ["token"] = member.AccessToken,
                            ["data_horario"] = tcc.TccSchedule!.ScheduledDate.ToString("dd/MM/yyyy HH:mm"),
                            ["local"] = tcc.TccSchedule.Location
                        });

                if ((await emailGateway.Send(notice))?.IsFailure == true)
                    logger.LogWarning("Aviso de avaliação não enviado ao membro {MemberId} do TCC {TccId}.", member.Id, tcc.Id);
            }
            catch (Exception)
            {
                logger.LogWarning("Aviso de avaliação não enviado ao membro {MemberId} do TCC {TccId}.", member.Id, tcc.Id);
            }
        }
    }
}
