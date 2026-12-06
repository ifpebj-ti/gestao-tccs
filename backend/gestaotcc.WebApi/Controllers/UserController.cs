using System.Security.Claims;
using System.Diagnostics;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Application.UseCases.User;
using gestaotcc.Application.UseCases;
using gestaotcc.Domain.Dtos.User;
using gestaotcc.Domain.Utils;
using gestaotcc.WebApi.ResponseModels;
using gestaotcc.WebApi.ResponseModels.User;
using gestaotcc.WebApi.Validators;
using gestaotcc.WebApi.Validators.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using gestaotcc.Infra.Database;

namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class UserController(ILogger<UserController> logger, IConfiguration configuration) : ControllerBase
{
    /// <summary>
    /// Adiciona um novo usuário no sistema
    /// </summary>
    /// <remarks>
    /// Para o campo Profile, pode ser as seguintes opções: ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, STUDENT, BANKING ou LIBRARY
    /// Para o campo de Shift, pode ser as seguintes opções: 1 = MORNING, 2 = AFTERNOON, 3 = NIGHT, 4 = DAYTIME
    /// </remarks>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR")]
    [HttpPost]
    public async Task<ActionResult<MessageSuccessResponseModel>> Create(
        [FromBody] CreateUserDTO data,
        [FromServices] CreateUserUseCase createUserUseCase,
        [FromServices] ICourseGateway courseGateway,
        [FromServices] IUserGateway userGateway,
        [FromServices] IAuditLogger auditLogger,
        [FromServices] AppDbContext dbContext)
    {
        var validator = new CreateUserValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidatorException(validationResult.ToString());
        }

        if (!TryGetRequester(out var requesterId)) return Unauthorized();
        var targetCampiCourse = await courseGateway.FindByCampiAndCourseId(data.CampusId, data.CourseId);
        if (targetCampiCourse is null) return BadRequest("Invalid campus/course combination.");

        if (!UserManagementAccessPolicy.CanCreate(
                requesterId,
                GetRequesterRoles(),
                GetRequesterCampiCourseId(),
                targetCampiCourse.Id,
                data.Profile))
        {
            await auditLogger.LogEventAsync(CreateAuditEvent("USER_CREATE", requesterId, "unresolved", "DENIED",
                newState: SecurityState(data.Profile, "UNSPECIFIED", targetCampiCourse.Id)));
            return Forbid();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var result = await createUserUseCase.Execute(data, configuration.GetValue<string>("COMBINATION_STRING_FOR_ACCESSCODE")!);

        if (result.IsFailure)
        {
            await transaction.RollbackAsync();
            dbContext.ChangeTracker.Clear();
            var existingTarget = await userGateway.FindByEmail(data.Email);
            await auditLogger.LogEventAsync(CreateAuditEvent("USER_CREATE", requesterId,
                existingTarget?.Id.ToString() ?? "unresolved", "FAILURE"));

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return result.ErrorDetails?.Status is 409
                ? Conflict(result.ErrorDetails)
                : NotFound();
        }

        var createdUser = result.Data!;
        await auditLogger.LogEventAsync(CreateAuditEvent("USER_CREATE", requesterId, createdUser.Id.ToString(), "SUCCESS",
            newState: SecurityState(createdUser.Profile.Select(profile => profile.Role), createdUser.Status, createdUser.CampiCourseId)));
        await transaction.CommitAsync();

        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Busca um usuário por meio do email
    /// </summary>
    [Authorize(Roles = "ADMIN")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-auth")]
    [HttpGet("email")]
    public async Task<ActionResult<FindUserByEmailDTO>> FindUserByEmail([FromQuery] string email, [FromServices] FindUserByEmailUseCase findUserByEmailUseCase)
    {
        var useCaseResult = await findUserByEmailUseCase.Execute(email);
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

        return Ok(useCaseResult.Data);
    }


    /// <summary>
    /// Buscar usuário por Id
    /// </summary>
    /// <param name="userId">Id do usuário.</param>
    [Authorize]
    [HttpGet("{userId}")]
    public async Task<ActionResult<UserResponse>> FindById([FromRoute] long userId, [FromServices] FindUserByIdUseCase findUserByIdUseCase)
    {
        if (!long.TryParse(User.FindFirst("userId")?.Value, out var requesterId) || requesterId <= 0) return Unauthorized();

        var useCaseResult = await findUserByIdUseCase.Execute(userId, requesterId);
        if(useCaseResult.IsFailure)
        {

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return useCaseResult.ErrorDetails?.Status is 409
                ? Conflict(useCaseResult.ErrorDetails)
                : NotFound(useCaseResult.ErrorDetails);
        }

        return Ok(UserResponseMethods.CreateUserResponseToFindUserById(useCaseResult.Data));
    }

    /// <summary>
    /// Buscar usuários por um filtro
    /// </summary>
    /// <remarks>
    /// Para o profile temos: ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, STUDENT, BANKING, LIBRARY
    /// </remarks>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR, ADVISOR")]
    [HttpGet("filter")]
    public async Task<ActionResult<List<FindAllUserByFilterDTO>>> FindAllByFilter([FromQuery] UserFilterDTO data,
        [FromServices] FindAllUserByFilterUseCase findAllUserByFilterUseCase)
    {
        if (GetRequesterCampiCourseId() is not { } campusCourseId) return Forbid();
        if (!User.IsInRole("ADMIN") && !User.IsInRole("COORDINATOR") && !User.IsInRole("SUPERVISOR") &&
            !string.Equals(data.Profile, "ADVISOR", StringComparison.OrdinalIgnoreCase)) return Forbid();

        var validator = new FindAllByFilterValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidatorException(validationResult.ToString());
        }
        
        var useCaseResult = await findAllUserByFilterUseCase.Execute(data, campusCourseId);
        
        return Ok(useCaseResult.Data);
    }

    /// <summary>
    /// Listar docentes disponíveis para assumir orientação em um campus/curso
    /// </summary>
    /// <param name="campiCourseId">Id do campus/curso</param>
    [Authorize(Roles = "STUDENT, ADVISOR, COORDINATOR, SUPERVISOR, ADMIN")]
    [HttpGet("available-advisors/{campiCourseId}")]
    public async Task<ActionResult<List<AvailableAdvisorDTO>>> FindAvailableAdvisors(
        [FromRoute] long campiCourseId,
        [FromServices] FindAvailableAdvisorsUseCase findAvailableAdvisorsUseCase)
    {
        if (campiCourseId <= 0) return BadRequest();
        if (!User.IsInRole("ADMIN") && GetRequesterCampiCourseId() != campiCourseId) return Forbid();

        var useCaseResult = await findAvailableAdvisorsUseCase.Execute(campiCourseId);
        return Ok(useCaseResult.Data);
    }

    /// <summary>
    /// Auto cadastro de estudantes
    /// Para o campo de Shift, pode ser as seguintes opções: 1 = MORNING, 2 = AFTERNOON, 3 = NIGHT, 4 = DAYTIME
    /// </summary>
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-auth")]
    [RequestSizeLimit(16 * 1024)]
    [AllowAnonymous]
    [HttpPost("autoregister")]
    public async Task<ActionResult<MessageSuccessResponseModel>> AutoRegister([FromBody] AutoRegisterDTO data,
        [FromServices] AutoRegisterUseCase autoRegisterUseCase,
        [FromServices] gestaotcc.WebApi.Config.RegistrationProof registrationProof)
    {
        if (registrationProof.Read(HttpContext) is not { } proof) return Unauthorized();
        var validator = new AutoRegisterValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidatorException(validationResult.ToString());
        }

        var result = await autoRegisterUseCase.Execute(data, configuration.GetValue<string>("COMBINATION_STRING_FOR_ACCESSCODE")!,
            invitation => gestaotcc.WebApi.Config.RegistrationProof.Matches(proof, invitation));

        if (result.IsFailure)
        {

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                500 => StatusCode(StatusCodes.Status500InternalServerError, result.ErrorDetails),
                _ => NotFound()
            };
        }

        registrationProof.Clear(HttpContext);
        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Atualizar informações do usuário
    /// </summary>
    /// <remarks>
    /// Para o campo Profile, pode ser as seguintes opções: ADMIN, COORDINATOR, SUPERVISOR, ADVISOR, STUDENT, BANKING ou LIBRARY
    /// Para o campo status, pode ser as seguintes opções: INACTIVE e ACTIVE
    /// Para o campo de Shift, pode ser as seguintes opções: 1 = MORNING, 2 = AFTERNOON, 3 = NIGHT, 4 = DAYTIME
    /// </remarks>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR")]
    [HttpPut]
    public async Task<ActionResult<MessageSuccessResponseModel>> Update(
        [FromBody] UpdateUserDTO data,
        [FromServices] UpdateUserUseCase updateUserUseCase,
        [FromServices] IUserGateway userGateway,
        [FromServices] ICourseGateway courseGateway,
        [FromServices] IAuditLogger auditLogger,
        [FromServices] AppDbContext dbContext)
    {
        var validator = new UpdateUserValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
        {
            throw new ValidatorException(validationResult.ToString());
        }

        if (!TryGetRequester(out var requesterId)) return Unauthorized();
        var target = await userGateway.FindById(data.Id);
        if (target is null) return NotFound();

        var targetCampiCourse = await courseGateway.FindByCampiAndCourseId(data.CampiId, data.CourseId);
        if (targetCampiCourse is null) return BadRequest("Invalid campus/course combination.");

        if (!UserManagementAccessPolicy.CanUpdate(
                requesterId,
                GetRequesterRoles(),
                GetRequesterCampiCourseId(),
                target,
                targetCampiCourse.Id,
                data.Profile,
                data.Status))
        {
            await auditLogger.LogEventAsync(CreateAuditEvent("USER_UPDATE", requesterId, target.Id.ToString(), "DENIED",
                SecurityState(target.Profile.Select(profile => profile.Role), target.Status, target.CampiCourseId),
                SecurityState(data.Profile, data.Status, targetCampiCourse.Id)));
            return Forbid();
        }

        var previousState = SecurityState(target.Profile.Select(profile => profile.Role), target.Status, target.CampiCourseId);
        var newState = SecurityState(data.Profile, data.Status, targetCampiCourse.Id);
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var result = await updateUserUseCase.Execute(data);

        if (result.IsFailure)
        {
            await transaction.RollbackAsync();
            dbContext.ChangeTracker.Clear();
            await auditLogger.LogEventAsync(CreateAuditEvent("USER_UPDATE", requesterId, target.Id.ToString(), "FAILURE", previousState));

            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return result.ErrorDetails?.Status switch
            {
                409 => Conflict(result.ErrorDetails),
                500 => StatusCode(StatusCodes.Status500InternalServerError, result.ErrorDetails),
                _ => NotFound()
            };
        }

        await auditLogger.LogEventAsync(CreateAuditEvent("USER_UPDATE", requesterId, target.Id.ToString(), "SUCCESS", previousState, newState));
        await transaction.CommitAsync();

        return Ok(new MessageSuccessResponseModel(result.Message));
    }

    /// <summary>
    /// Buscar todos os usuários com paginação.
    /// </summary>
    /// <param name="pageNumber">Número da página.</param>
    /// <param name="pageSize">Tamanho da página.</param>
    [Authorize(Roles = "ADMIN, COORDINATOR, SUPERVISOR")]
    [HttpGet("all")]
    public async Task<ActionResult<PagedResultResponse<List<FindAllUserDTO>>>> FindAll(
        [FromServices] FindAllUserUseCase findAllUserUseCase,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10)
    {
        if (pageNumber < 1 || pageSize is < 1 or > FindAllUserUseCase.MaxPageSize)
            return BadRequest($"pageNumber deve ser positivo e pageSize deve estar entre 1 e {FindAllUserUseCase.MaxPageSize}.");

        var result = await findAllUserUseCase.Execute(pageNumber, pageSize);
        if (result.IsFailure)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            result.ErrorDetails!.Type = endpointUrl;
            return BadRequest(result.ErrorDetails);
        }

        return Ok(result.Data);
    }
    private bool TryGetRequester(out long requesterId) =>
        long.TryParse(User.FindFirst("userId")?.Value, out requesterId) && requesterId > 0;

    private IEnumerable<string> GetRequesterRoles() =>
        User.Claims
            .Where(claim => claim.Type == ClaimTypes.Role || claim.Type == "role")
            .Select(claim => claim.Value);

    private long? GetRequesterCampiCourseId() =>
        long.TryParse(User.FindFirst("campiCourseId")?.Value, out var campiCourseId) && campiCourseId > 0
            ? campiCourseId
            : null;

    private AuditEventData CreateAuditEvent(string action, long actorId, string targetId, string result,
        AuditUserSecurityState? previousState = null, AuditUserSecurityState? newState = null) =>
        new(action, actorId.ToString(), targetId, result,
            Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier, previousState, newState);

    private static AuditUserSecurityState SecurityState(IEnumerable<string> profiles, string status, long? campiCourseId) =>
        new(profiles.Distinct().OrderBy(profile => profile).ToArray(), status, campiCourseId);

}
