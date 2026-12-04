using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Dtos.User;
using gestaotcc.Domain.Errors;
using gestaotcc.Domain.Exceptions;
using gestaotcc.Domain.Utils;

namespace gestaotcc.Application.UseCases.User;
public class UpdateUserUseCase(IUserGateway userGateway, IProfileGateway profileGateway, ICourseGateway courseGateway, IAppLoggerGateway<UpdateUserUseCase> logger)
{
    public async Task<ResultPattern<string>> Execute(UpdateUserDTO data)
    {
        logger.LogInformation("Iniciando atualização para usuário com Id: {id}", data.Id);

        var user = await userGateway.FindById(data.Id);
        if(user is null)
        {
            logger.LogWarning("Usuário com id {id} não encontrado", data.Id);
            return ResultPattern<string>.FailureResult("Erro ao atualizar usuário", 500);
        }

        var normalizedEmail = data.Email.Trim().ToLowerInvariant();
        var existingWithEmail = await userGateway.FindByEmail(normalizedEmail);
        if (existingWithEmail is not null && existingWithEmail.Id != user.Id)
        {
            logger.LogWarning("Falha na atualização do usuário {Id}: e-mail já pertence ao usuário {ExistingId}.", data.Id, existingWithEmail.Id);
            return ResultPattern<string>.FailureResult("E-mail já está em uso por outro usuário.", 409);
        }

        var expandedProfileRoles = ProfileHelper.ExpandProfiles(data.Profile);
        var profile = await profileGateway.FindByRole(expandedProfileRoles);

        var campus = await courseGateway.FindByCampiAndCourseId(data.CampiId, data.CourseId);

        user.Name = data.Name;
        user.Email = normalizedEmail;
        user.Registration = data.Registration;
        user.SIAPE = data.Siape;
        user.CPF = data.Cpf;
        user.CampiCourseId = campus.Id;
        user.Profile = profile;
        user.Status = data.Status;
        user.Phone = data.Phone;
        user.UserClass = data.UserClass;
        user.Shift = EnumExtension.GetDescription(data.Shift);
        user.Titration = data.Titration;

        try
        {
            await userGateway.Update(user);
        }
        catch (DuplicateEmailException ex)
        {
            logger.LogWarning("Falha na atualização do usuário {Id} por unicidade de e-mail: {Message}", data.Id, ex.Message);
            return ResultPattern<string>.FailureResult(ex.Message, 409);
        }

        logger.LogInformation("Usuário com id {id} atualizado com sucesso", user.Id);
        return ResultPattern<string>.SuccessResult();
    }
}

