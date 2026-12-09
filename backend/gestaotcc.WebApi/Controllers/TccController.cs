using FluentValidation;
using RangeAttribute = System.ComponentModel.DataAnnotations.RangeAttribute;
using gestaotcc.Application.UseCases.Tcc;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.WebApi.InputModel;
using gestaotcc.WebApi.ResponseModels;
using gestaotcc.WebApi.Validators.Tcc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;

namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TccController : ControllerBase
{
    /// <summary>
    /// Criar uma nova proposta de tcc
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR")]
    [HttpPost]
    public async Task<ActionResult<MessageSuccessResponseModel>> Create([FromBody] CreateTccDTO data,
        [FromServices] CreateTccUseCase createTccUseCase)
    {
        var validator = new CreateTccValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var result = await createTccUseCase.Execute(data);
        if (result.IsFailure)
        {

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : NotFound();
        }

        return Ok(new MessageSuccessResponseModel(result.Message));
    }
    /// <summary>
    /// Enviar código de verificação para o e-mail do estudante (Primeiro Acesso)
    /// </summary>
    [AllowAnonymous]
    [HttpPost("code/send")]
    [RequestSizeLimit(16 * 1024)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-auth")]
    public async Task<ActionResult<MessageSuccessResponseModel>> SendVerificationCode(
        [FromBody] SendStudentVerificationCodeDTO data,
        [FromServices] SendStudentVerificationCodeUseCase sendStudentVerificationCodeUseCase)
    {
        var validator = new SendStudentVerificationCodeValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var result = await sendStudentVerificationCodeUseCase.Execute(data);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : BadRequest(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel("Código de acesso enviado com sucesso para o e-mail informado."));
    }

    /// <summary>
    /// Verificar código de primeiro acesso enviado no cadastro de proposta
    /// </summary>
    [AllowAnonymous]
    [HttpPost("code/verify")]
    [RequestSizeLimit(16 * 1024)]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-auth")]
    public async Task<ActionResult<MessageSuccessResponseModel>> VerifyCode([FromBody] VerifyCodeInviteTccDTO data,
        [FromServices] VerifyCodeInviteTccUseCase verifyCodeInviteTccUseCase,
        [FromServices] gestaotcc.WebApi.Config.RegistrationProof registrationProof)
    {
        var validator = new VerifyCodeInviteValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var result = await verifyCodeInviteTccUseCase.Execute(data);
        if (result.IsFailure)
        {

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : NotFound(result.ErrorDetails);
        }

        registrationProof.Issue(HttpContext, result.Data);
        return Ok(new MessageSuccessResponseModel("Código verificado com sucesso"));
    }

    /// <summary>
    /// Busca todos os tccs baseado no filtro
    /// </summary>
    /// <remarks>
    /// O StatusTcc pode ser: COMPLETED e IN_PROGRESS.
    /// </remarks>
    [Authorize]
    [HttpGet("filter")]
    public async Task<ActionResult<List<FindAllTccByFilterDTO>>> FindAllTccByFilter([FromQuery] TccFilterDTO tccFilter,
        [FromServices] FindAllTccByFilterUseCase findAllTccByFilterUseCase)
    {
        var campiCourseId = User.FindFirst("campiCourseId")?.Value;
        long parsedCampiCourseId = 0;
        if (!string.IsNullOrEmpty(campiCourseId))
        {
            long.TryParse(campiCourseId, out parsedCampiCourseId);
        }
        
        var useCaseResult = await findAllTccByFilterUseCase.Execute(tccFilter, parsedCampiCourseId);

        return Ok(useCaseResult.Data);
    }

    /// <summary>
    /// Busca as informações de um tcc
    /// </summary>
    [Authorize]
    [HttpGet]
    public async Task<ActionResult<FindTccDTO>> FindTcc([FromQuery] long tccId,
        [FromServices] FindTccUseCase findTccUseCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId) || userId <= 0) return Unauthorized();

        var result = await findTccUseCase.Execute(tccId, userId);
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return NotFound(result.ErrorDetails);
        }
        return Ok(result.Data);
    }

    /// <summary>
    /// Busca workflow de assinaturas de um tcc
    /// </summary>
    /// <remarks>Caso deseje retornar o workflow do tcc do usuário não mande o tccId</remarks>
    /// <param name="tccId"></param>
    [Authorize]
    [HttpGet("workflow")]
    public async Task<ActionResult<FindTccWorkflowDTO>> FindTccWorkflow([FromServices] FindTccWorkflowUseCase findWorkflowUseCase,
        [FromQuery] long? tccId, [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (tccId.HasValue && !await access.CanRead(tccId.Value, userId)) return NotFound();

        var result = await findWorkflowUseCase.Execute(tccId, userId);
        if (result.IsFailure) return NotFound(result.ErrorDetails);
        return Ok(result.Data);
    }

    [Authorize(Roles = "ADVISOR")]
    [HttpPost("{tccId:long}/workflow/advance-development")]
    public async Task<ActionResult> AdvanceDevelopment(long tccId, [FromServices] AdvanceTccDevelopmentUseCase advance)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        var result = await advance.Execute(tccId, userId);
        return result.IsSuccess ? NoContent() : StatusCode(result.ErrorDetails?.Status ?? StatusCodes.Status400BadRequest, result.ErrorDetails);
    }

    /// <summary>
    /// Vincular usuário de banca para o TCC
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPost("banking")]
    public async Task<ActionResult<MessageSuccessResponseModel>> LinkBankingUser([FromBody] LinkBankingUserDTO data,
        [FromServices] LinkBankingUserUseCase linkBankingUserUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null) return Unauthorized();

        var result = await linkBankingUserUseCase.Execute(data, long.Parse(userIdClaim));
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                403 => StatusCode(403, result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
            };
        }
        return Ok(new MessageSuccessResponseModel("Usuário de banca vinculado com sucesso"));
    }

    /// <summary>
    /// Solicitar cancelamento do TCC
    /// </summary>
    [Authorize(Roles = "STUDENT")]
    [HttpPost("cancellation/request")]
    public async Task<ActionResult<MessageSuccessResponseModel>> RequestCancellation([FromBody] RequestCancellationTccDTO data,
        [FromServices] RequestCancellationTccUseCase requestCancellationTccUseCase, [FromServices] TccAccessUseCase access)
    {
        var validator = new RequestCancellationTccValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanRequestCancellation(data.IdTcc, userId)) return NotFound();

        var result = await requestCancellationTccUseCase.Execute(data);
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : NotFound(result.ErrorDetails);
        }
        return Ok(new MessageSuccessResponseModel("Solicitação de cancelamento do TCC realizada com sucesso"));
    }

    /// <summary>
    /// Aprovar cancelamento do TCC
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPost("cancellation/approve")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ApproveCancellation([FromQuery] long tccId,
        [FromServices] ApproveCancellationTccUseCase approveCancellationTccUseCase, [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanManage(tccId, userId)) return NotFound();

        var result = await approveCancellationTccUseCase.Execute(tccId);
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : NotFound(result.ErrorDetails);
        }
        return Ok(new MessageSuccessResponseModel("Cancelamento do TCC aprovado com sucesso"));
    }

    /// <summary>
    /// Solicitar substituição (estudante) ou afastamento (orientador) de orientação de TCC
    /// </summary>
    [Authorize(Roles = "STUDENT, ADVISOR")]
    [HttpPost("advisor-change/request")]
    public async Task<ActionResult<MessageSuccessResponseModel>> RequestAdvisorChange(
        [FromBody] RequestAdvisorChangeDTO data,
        [FromServices] RequestAdvisorChangeUseCase requestAdvisorChangeUseCase)
    {
        var validator = new RequestAdvisorChangeValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null || !long.TryParse(userIdClaim, out var userId)) 
            return Unauthorized();

        var result = await requestAdvisorChangeUseCase.Execute(data, userId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            if (result.ErrorDetails != null)
                result.ErrorDetails.Type = endpointUrl;

            return result.ErrorDetails?.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => StatusCode(403, result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                _ => StatusCode(500, result.ErrorDetails)
            };
        }

        return Ok(new MessageSuccessResponseModel(result.Data ?? "Solicitação enviada com sucesso"));
    }

    /// <summary>
    /// Consultar solicitação pendente de substituição/afastamento de orientador de um TCC
    /// </summary>
    [Authorize]
    [HttpGet("advisor-change")]
    public async Task<ActionResult<FindTccAdvisorChangeDTO?>> GetPendingAdvisorChange(
        [FromQuery] long tccId,
        [FromServices] FindPendingAdvisorChangeUseCase findPendingAdvisorChangeUseCase,
        [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanRead(tccId, userId)) return NotFound();

        var result = await findPendingAdvisorChangeUseCase.Execute(tccId);
        if (result.IsFailure)
        {
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        return Ok(result.Data);
    }

    /// <summary>
    /// Solicitar afastamento da orientação de TCC pelo próprio docente orientador (Anexo V)
    /// </summary>
    /// <param name="id">Id do TCC</param>
    [Authorize(Roles = "ADVISOR")]
    [HttpPost("{id}/request-advisor-departure")]
    public async Task<ActionResult<MessageSuccessResponseModel>> RequestAdvisorDeparture(
        [FromRoute] long id,
        [FromBody] RequestAdvisorDepartureInputModel data,
        [FromServices] RequestAdvisorDepartureUseCase requestAdvisorDepartureUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null || !long.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(data.Reason) || data.Reason.Trim().Length < 10)
            return BadRequest(new { detail = "Justificativa obrigatória e deve ter ao menos 10 caracteres." });

        if (data.SuggestedAdvisorId <= 0)
            return BadRequest(new { detail = "É obrigatório indicar um docente substituto disponível." });

        var dto = new RequestAdvisorDepartureDTO(id, data.Reason.Trim(), data.SuggestedAdvisorId);
        var result = await requestAdvisorDepartureUseCase.Execute(dto, userId);

        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            if (result.ErrorDetails != null)
                result.ErrorDetails.Type = endpointUrl;

            return result.ErrorDetails?.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => StatusCode(403, result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                _ => StatusCode(500, result.ErrorDetails)
            };
        }

        return Ok(new MessageSuccessResponseModel(result.Data ?? "Solicitação de afastamento enviada com sucesso"));
    }

    /// <summary>
    /// Visualizar solicitação de cancelamento do TCC
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpGet("cancellation")]
    public async Task<ActionResult<FindTccCancellationDTO>> FindTccCancellation([FromQuery] long tccId,
        [FromServices] FindTccCancellationUseCase findTccCancellationUseCase,
        [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanManage(tccId, userId)) return NotFound();

        var result = await findTccCancellationUseCase.Execute(tccId);
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return NotFound(result.ErrorDetails);
        }

        return Ok(result.Data);
    }

    /// <summary>
    /// Criar o agendamento de defesa do TCC
    /// </summary>
    /// <remarks>A localização do agendamento pode ser tanto uma sala física quanto um link de reunião online.</remarks>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPost("schedule")]
    public async Task<ActionResult<MessageSuccessResponseModel>> CreateSchedule([FromBody] ScheduleTccDTO data,
        [FromServices] CreateScheduleTccUseCase createScheduleTccUseCase)
    {
        var validator = new CreateScheduleTccValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null) return Unauthorized();
        
        var result = await createScheduleTccUseCase.Execute(data, long.Parse(userIdClaim));
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => StatusCode(403, result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
            };
        }
        return Ok(new MessageSuccessResponseModel("Agendamento de defesa do TCC criado com sucesso"));
    }

    /// <summary>
    /// Editar o agendamento de defesa do TCC
    /// </summary>
    /// <remarks>A localização do agendamento pode ser tanto uma sala física quanto um link de reunião online.</remarks>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPut("schedule")]
    public async Task<ActionResult<MessageSuccessResponseModel>> EditSchedule([FromBody] ScheduleTccDTO data,
        [FromServices] EditScheduleTccUseCase editScheduleTccUseCase)
    {
        var validator = new EditScheduleTccValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null) return Unauthorized();
        
        var result = await editScheduleTccUseCase.Execute(data, long.Parse(userIdClaim));
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => StatusCode(403, result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
            };
        }
        return Ok(new MessageSuccessResponseModel("Agendamento de defesa do TCC editado com sucesso"));
    }

    /// <summary>
    /// Enviar email com os dados do agendamento de defesa do TCC para os usuários vinculados
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPost("schedule/email")]
    public async Task<ActionResult<MessageSuccessResponseModel>> SendScheduleEmail([FromQuery] long tccId,
        [FromServices] SendScheduleEmailUseCase sendScheduleEmailUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (userIdClaim == null) return Unauthorized();
        
        var result = await sendScheduleEmailUseCase.Execute(tccId, long.Parse(userIdClaim));
        if (result.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                403 => StatusCode(403, result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
            };
        }
        return Ok(new MessageSuccessResponseModel(result.Data));
    }

    /// <summary>
    /// Baixar arquivo de calendário (.ics) da defesa do TCC
    /// </summary>
    /// <param name="tccId">Id do tcc</param>
    [Authorize]
    [HttpGet("{tccId}/schedule/calendar.ics")]
    public async Task<IActionResult> DownloadScheduleCalendar(
        [FromRoute] long tccId,
        [FromServices] ITccGateway tccGateway,
        [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanRead(tccId, userId)) return NotFound();

        var tcc = await tccGateway.FindTccScheduling(tccId);
        if (tcc is null || tcc.TccSchedule is null)
            return NotFound("Agendamento de defesa não encontrado para este TCC.");

        var ics = CalendarEventHelper.BuildIcsContent(
            tcc.Id,
            tcc.Title ?? "TCC",
            tcc.Summary,
            tcc.TccSchedule.Location,
            tcc.TccSchedule.ScheduledDate);

        var bytes = System.Text.Encoding.UTF8.GetBytes(ics);
        Response.Headers.CacheControl = "private, no-store";
        return File(bytes, "text/calendar; charset=utf-8", $"defesa-tcc-{tccId}.ics");
    }

    /// <summary>
    /// Reenviar código de convite para o tcc
    /// </summary>
    /// <param name="tccId">Id do tcc</param>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPut("invite/code/{tccId}")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ResendInvitationCode([FromRoute] long tccId, [FromBody] string userEmail,
        [FromServices] ResendInvitationCodeTccUseCase resendInvitationCodeTccUseCase, [FromServices] TccAccessUseCase access)
    {
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanManage(tccId, userId)) return NotFound();

        var useCaseResult = await resendInvitationCodeTccUseCase.Execute(userEmail, tccId);
        if (useCaseResult.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;
            // Retornando erro apropriado
            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(useCaseResult.Message));
    }

    /// <summary>
    /// Atualizar tcc
    /// </summary>
    /// <param name="tccId">Id do tcc</param>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPut("{tccId}")]
    public async Task<ActionResult<MessageSuccessResponseModel>> Update([FromBody] UpdateTccDTO data,
        [FromRoute] long tccId, [FromServices] UpdateTccUseCase updateTccUseCase, [FromServices] TccAccessUseCase access)
    {
        var validator = new UpdateTccValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }
        
        if (!TryGetRequester(out var userId)) return Unauthorized();
        if (!await access.CanManage(tccId, userId)) return NotFound();

        var useCaseResult = await updateTccUseCase.Execute(data, tccId);
        if (useCaseResult.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;
            
            return useCaseResult.ErrorDetails?.Status is 500
                ? StatusCode(StatusCodes.Status500InternalServerError, useCaseResult.ErrorDetails)
                : NotFound();
        }

        return Ok(new MessageSuccessResponseModel(useCaseResult.Message));
    }
    /// <summary>
    /// Concluir a apresentação do TCC e enviar emails para a banca com links para avaliação
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpPost("{tccId}/conclude-presentation")]
    public async Task<ActionResult<object>> ConcludePresentation([FromRoute] long tccId,
        [FromServices] ConcludePresentationUseCase concludePresentationUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (!long.TryParse(userIdClaim, out var userId)) return Unauthorized();

        var result = await concludePresentationUseCase.Execute(tccId, userId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => StatusCode(403, result.ErrorDetails),
                404 => NotFound(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
            };
        }

        return Ok(new { message = result.Message, token = result.Data });
    }

    /// <summary>
    /// Receber a avaliação de um membro da banca (Nota e Parecer)
    /// </summary>
    [AllowAnonymous]
    [HttpPost("evaluate")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-auth")]
    public async Task<ActionResult<object>> Evaluate([FromBody] EvaluateTccDTO data,
        [FromServices] EvaluateTccUseCase evaluateTccUseCase)
    {
        var result = await evaluateTccUseCase.Execute(data);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 400
                ? BadRequest(result.ErrorDetails)
                : result.ErrorDetails?.Status is 401
                ? Unauthorized(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : StatusCode(result.ErrorDetails?.Status ?? StatusCodes.Status500InternalServerError, result.ErrorDetails);
        }
        return Ok(new { message = "Avaliação salva com sucesso!", tccId = result.Data });
    }

    [Authorize]
    [HttpGet("banking/pending-evaluations")]
    public async Task<ActionResult<List<PendingInternalBankingEvaluationDTO>>> FindPendingInternalBankingEvaluations(
        [FromServices] FindPendingInternalBankingEvaluationsUseCase useCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return Unauthorized();
        return Ok(await useCase.Execute(userId));
    }

    [Authorize]
    [HttpPost("evaluate/internal")]
    public async Task<ActionResult<object>> EvaluateAsRegisteredUser(
        [FromBody] EvaluateRegisteredTccInputModel data,
        [FromServices] EvaluateTccUseCase useCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return Unauthorized();
        var result = await useCase.ExecuteRegisteredUser(data.TccId, userId, data.Grade, data.EvaluationComments, data.EvaluationDetails);
        if (result.IsFailure)
        {
            result.ErrorDetails!.Type = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            return result.ErrorDetails.Status switch
            {
                400 => BadRequest(result.ErrorDetails),
                403 => Forbid(),
                404 => NotFound(result.ErrorDetails),
                409 => Conflict(result.ErrorDetails),
                _ => StatusCode(result.ErrorDetails.Status ?? 500, result.ErrorDetails)
            };
        }

        return Ok(new { tccId = result.Data });
    }

    /// <summary>
    /// Fazer upload do arquivo PDF do TCC (Monografia)
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, STUDENT")]
    [HttpPost("{tccId}/upload-file")]
    [RequestSizeLimit(gestaotcc.Application.Helpers.PdfUploadPolicy.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = gestaotcc.Application.Helpers.PdfUploadPolicy.MaxRequestBytes)]
    public async Task<ActionResult<MessageSuccessResponseModel>> UploadTccFile([FromRoute] long tccId, IFormFile file,
        [FromServices] UploadTccFileUseCase uploadTccFileUseCase)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { Message = "Nenhum arquivo enviado" });
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (!long.TryParse(userIdClaim, out var userId) || userId <= 0) return Unauthorized();
        if (file.Length > gestaotcc.Application.Helpers.PdfUploadPolicy.MaxBytes)
            return StatusCode(413, new { Message = "O arquivo excede 20 MB." });
        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        var fileBytes = memoryStream.ToArray();
        var result = await uploadTccFileUseCase.Execute(tccId, userId, fileBytes, file.FileName, file.ContentType);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }
        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Fazer upload do arquivo PDF da versão final do TCC pós-banca
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, STUDENT")]
    [HttpPost("{tccId}/upload-final-file")]
    [RequestSizeLimit(gestaotcc.Application.Helpers.PdfUploadPolicy.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = gestaotcc.Application.Helpers.PdfUploadPolicy.MaxRequestBytes)]
    public async Task<ActionResult<MessageSuccessResponseModel>> UploadFinalTccFile(
        [FromRoute] long tccId, 
        IFormFile file,
        [FromServices] UploadFinalTccFileUseCase uploadFinalTccFileUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var userId) || userId <= 0)
            return Unauthorized();

        if (file == null || file.Length == 0)
            return BadRequest(new { Message = "Nenhum arquivo enviado" });

        if (file.Length > gestaotcc.Application.Helpers.PdfUploadPolicy.MaxBytes)
            return StatusCode(413, new { Message = "O arquivo excede 20 MB." });
        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        var fileBytes = memoryStream.ToArray();

        var result = await uploadFinalTccFileUseCase.Execute(tccId, userId, fileBytes, file.FileName, file.ContentType);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Confirmar o recebimento da versão final em capa dura pela coordenação
    /// </summary>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR")]
    [HttpPatch("{tccId}/confirm-hardcover")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ConfirmHardCover(
        [FromRoute, Range(1, long.MaxValue)] long tccId,
        [FromServices] ConfirmHardCoverUseCase confirmHardCoverUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var coordinatorUserId))
            return Unauthorized();

        var result = await confirmHardCoverUseCase.Execute(tccId, coordinatorUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Baixar o arquivo PDF da versão final do TCC
    /// </summary>
    [Authorize]
    [HttpGet("{tccId}/final-file/download")]
    public async Task<IActionResult> DownloadFinalTccFile(
        [FromRoute] long tccId,
        [FromServices] DownloadFinalTccFileUseCase downloadFinalTccFileUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var result = await downloadFinalTccFileUseCase.Execute(tccId, userId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Access-Control-Expose-Headers"] = "Content-Disposition";
        return File(result.Data.File, "application/pdf", result.Data.FileName);
    }
        
    /// <summary>
    /// Submeter proposta de TCC pelo estudante
    /// </summary>
    [Authorize(Roles = "STUDENT")]
    [HttpPost("proposal")]
    public async Task<ActionResult<MessageSuccessResponseModel>> SubmitProposal(
        [FromBody] SubmitTccProposalDTO data,
        [FromServices] SubmitTccProposalUseCase submitTccProposalUseCase)
    {
        var validator = new SubmitTccProposalValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var studentUserId))
        {
            return Unauthorized();
        }
        var result = await submitTccProposalUseCase.Execute(data, studentUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : result.ErrorDetails?.Status is 400
                ? BadRequest(result.ErrorDetails)
                : NotFound(result.ErrorDetails);
        }
        return Ok(new MessageSuccessResponseModel($"Proposta submetida com sucesso. ID: {result.Data}"));
    }


    /// <summary>
    /// Aprovar proposta de TCC pelo orientador
    /// </summary>
    [Authorize(Roles = "ADVISOR")]
    [HttpPatch("{id}/approve-proposal")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ApproveProposal(
        [FromRoute] long id,
        [FromServices] ApproveTccProposalUseCase approveTccProposalUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var advisorUserId))
        {
            return Unauthorized();
        }

        var result = await approveTccProposalUseCase.Execute(id, advisorUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Data));
    }

    /// <summary>
    /// Recusar proposta de TCC pelo orientador (com justificativa)
    /// </summary>
    [Authorize(Roles = "ADVISOR")]
    [HttpPatch("{id}/reject-proposal")]
    public async Task<ActionResult<MessageSuccessResponseModel>> RejectProposal(
        [FromRoute] long id,
        [FromBody] RejectTccProposalDTO data,
        [FromServices] RejectTccProposalUseCase rejectTccProposalUseCase)
    {
        var validator = new RejectTccProposalValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var advisorUserId))
        {
            return Unauthorized();
        }

        var result = await rejectTccProposalUseCase.Execute(id, data, advisorUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : result.ErrorDetails?.Status is 400
                ? BadRequest(result.ErrorDetails)
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Data));
    }

    /// <summary>
    /// Reformular proposta de TCC recusada pelo estudante
    /// </summary>
    [Authorize(Roles = "STUDENT")]
    [HttpPatch("{id}/reformulate-proposal")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ReformulateProposal(
        [FromRoute] long id,
        [FromBody] ReformulateTccProposalDTO data,
        [FromServices] ReformulateTccProposalUseCase reformulateTccProposalUseCase)
    {
        var validator = new ReformulateTccProposalValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.ToString());
        }

        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var studentUserId))
        {
            return Unauthorized();
        }

        var result = await reformulateTccProposalUseCase.Execute(id, data, studentUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Data));
    }

    /// <summary>
    /// Cancelar proposta de TCC pelo estudante
    /// </summary>
    [Authorize(Roles = "STUDENT")]
    [HttpPatch("{id}/cancel-proposal")]
    public async Task<ActionResult<MessageSuccessResponseModel>> CancelProposal(
        [FromRoute] long id,
        [FromServices] CancelTccProposalUseCase cancelTccProposalUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var studentUserId))
        {
            return Unauthorized();
        }

        var result = await cancelTccProposalUseCase.Execute(id, studentUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel(result.Data));
    }

    /// <summary>
    /// Retorna todas as pendências de coordenação: TCCs aguardando capa dura,
    /// encaminhamento à biblioteca e solicitações de cancelamento.
    /// </summary>
    [Authorize(Roles = "COORDINATOR, SUPERVISOR")]
    [HttpGet("coordination-pending")]
    public async Task<ActionResult<CoordinationPendingDTO>> GetCoordinationPending(
        [FromServices] FindCoordinationPendingUseCase findCoordinationPendingUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var coordinatorUserId))
            return Unauthorized();

        var result = await findCoordinationPendingUseCase.Execute(coordinatorUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        return Ok(result.Data);
    }

    [Authorize(Roles = "COORDINATOR")]
    [HttpPatch("{id}/advisor-change/approve")]
    public async Task<IActionResult> ApproveAdvisorChange([FromRoute, Range(1, long.MaxValue)] long id,
        [FromServices] ApproveAdvisorChangeUseCase useCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return Unauthorized();
        var result = await useCase.Execute(id, userId);
        if (result.IsFailure) return result.ErrorDetails?.Status switch
        {
            400 => BadRequest(result.ErrorDetails), 401 => Unauthorized(), 403 => Forbid(),
            404 => NotFound(result.ErrorDetails), 409 => Conflict(result.ErrorDetails),
            _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
        };
        return Ok(new MessageSuccessResponseModel("Substituição de orientador homologada com sucesso."));
    }

    [Authorize(Roles = "COORDINATOR")]
    [HttpPatch("{id}/advisor-change/reject")]
    public async Task<IActionResult> RejectAdvisorChange([FromRoute, Range(1, long.MaxValue)] long id, [FromBody] RejectAdvisorChangeDTO dto,
        [FromServices] RejectAdvisorChangeUseCase useCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var userId)) return Unauthorized();
        var result = await useCase.Execute(id, userId, dto);
        if (result.IsFailure) return result.ErrorDetails?.Status switch
        {
            400 => BadRequest(result.ErrorDetails), 401 => Unauthorized(), 403 => Forbid(),
            404 => NotFound(result.ErrorDetails), 409 => Conflict(result.ErrorDetails),
            _ => StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails)
        };
        return Ok(new MessageSuccessResponseModel("Solicitação de substituição recusada."));
    }

    /// <summary>
    /// Encaminha o TCC com cópia física em capa dura confirmada para a Biblioteca do Campus.
    /// Apenas a Coordenação do Curso pode executar esta ação.
    /// </summary>
    [Authorize(Roles = "COORDINATOR, SUPERVISOR")]
    [HttpPatch("{tccId}/forward-library")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ForwardToLibrary(
        [FromRoute, Range(1, long.MaxValue)] long tccId,
        [FromServices] ForwardToLibraryUseCase forwardToLibraryUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var coordinatorUserId))
            return Unauthorized();

        var result = await forwardToLibraryUseCase.Execute(tccId, coordinatorUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            return result.ErrorDetails?.Status is 400
                ? BadRequest(result.ErrorDetails)
                : result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel("TCC encaminhado com sucesso para a Biblioteca do Campus."));
    }

    /// <summary>
    /// Homologa o recebimento do TCC no acervo da Biblioteca, informando código de catalogação opcional,
    /// e marca o TCC como concluído (COMPLETED). Apenas o setor da Biblioteca ou Admin pode executar esta ação.
    /// </summary>
    [Authorize(Roles = "LIBRARY, ADMIN")]
    [HttpPatch("{tccId}/confirm-library")]
    public async Task<ActionResult<MessageSuccessResponseModel>> ConfirmLibrary(
        [FromRoute] long tccId,
        [FromBody] ConfirmLibraryReceiptDTO? dto,
        [FromServices] ConfirmLibraryReceiptUseCase confirmLibraryReceiptUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var librarianUserId))
            return Unauthorized();

        var result = await confirmLibraryReceiptUseCase.Execute(tccId, librarianUserId, dto ?? new ConfirmLibraryReceiptDTO());
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            return result.ErrorDetails?.Status is 400
                ? BadRequest(result.ErrorDetails)
                : result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : result.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(result.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel("TCC homologado com sucesso no acervo da Biblioteca e marcado como concluído."));
    }

    /// <summary>
    /// Retorna todos os TCCs que aguardam homologação no acervo da Biblioteca
    /// e o histórico recente de TCCs catalogados. Acesso restrito a LIBRARY e ADMIN.
    /// </summary>
    [Authorize(Roles = "LIBRARY, ADMIN")]
    [HttpGet("library-pending")]
    public async Task<ActionResult<LibraryPendingDTO>> GetLibraryPending(
        [FromServices] FindLibraryPendingUseCase findLibraryPendingUseCase)
    {
        var userIdClaim = User.FindFirst("userId")?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !long.TryParse(userIdClaim, out var librarianUserId))
            return Unauthorized();

        var result = await findLibraryPendingUseCase.Execute(librarianUserId);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return StatusCode(result.ErrorDetails?.Status ?? 500, result.ErrorDetails);
        }

        return Ok(result.Data);
    }

    private bool TryGetRequester(out long userId) =>
        long.TryParse(User.FindFirst("userId")?.Value, out userId) && userId > 0;
}


