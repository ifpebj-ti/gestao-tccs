using gestaotcc.Application.UseCases.Auth;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Auth;
using gestaotcc.WebApi.ResponseModels;
using gestaotcc.WebApi.ResponseModels.Auth;
using gestaotcc.WebApi.Config;
using gestaotcc.WebApi.Validators;
using gestaotcc.WebApi.Validators.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using Microsoft.AspNetCore.RateLimiting;


namespace gestaotcc.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[RequestSizeLimit(16 * 1024)]
[EnableRateLimiting("public-auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuthController(ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>
    /// Realiza login no sistema
    /// </summary>
    /// <remarks>
    /// A propriedade isDevTest implica dizer que é um usuario do tipo teste ou não. Se for true é um usuario tipo teste.
    /// A proprieda IsTempDevTestPassword implica dizer que a senha ainda é a padrão ou não. Se for true ainda é.
    /// </remarks>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseModel>> Login([FromBody] LoginDTO data, [FromServices] LoginUseCase loginUseCase)
        => await CompletePasswordSignIn(data, loginUseCase);

    [AllowAnonymous]
    [HttpPost("session/login")]
    [Consumes("application/json")]
    public Task<ActionResult> SignInBrowser([FromBody] LoginDTO data, [FromServices] LoginUseCase loginUseCase,
        [FromServices] IBrowserSessionService sessions) => CompletePasswordSignIn(data, loginUseCase, sessions);

    private async Task<ActionResult> CompletePasswordSignIn(LoginDTO data, LoginUseCase loginUseCase,
        IBrowserSessionService? browserSessions = null)
    {
        var validator = new LoginValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
            throw new ValidatorException(validationResult.ToString());
        var useCaseResult = await loginUseCase.Execute(data.Email, data.Password);

        if (!useCaseResult.IsSuccess)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return StatusCode(useCaseResult.ErrorDetails?.Status ?? 400, useCaseResult.ErrorDetails);
        }

        if (browserSessions is not null)
        {
            var session = await browserSessions.Issue(HttpContext, useCaseResult.Data.AccessToken);
            return session is null ? Unauthorized() : Ok(new { session });
        }

        return Ok(new LoginResponseModel(useCaseResult.Data.AccessToken, useCaseResult.Data.IsDevTest, useCaseResult.Data.IsTempDevTestPassword));
    }

    [AllowAnonymous]
    [DisableRateLimiting]
    [HttpGet("session")]
    public IActionResult BrowserSession() => User.Identity?.AuthenticationType == "GradusBrowser"
        ? Ok(new { session = BrowserSessionService.Display(User) })
        : Unauthorized();

    [AllowAnonymous]
    [DisableRateLimiting]
    [HttpPost("logout")]
    public async Task<IActionResult> LogoutBrowserSession([FromServices] IBrowserSessionService sessions,
        [FromServices] IUserGateway users)
    {
        if (User.Identity?.AuthenticationType == "GradusBrowser")
        {
            await sessions.Revoke(HttpContext);
            return NoContent();
        }

        if (!Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return BadRequest();

        if (User.Identity?.IsAuthenticated != true ||
            !long.TryParse(User.FindFirst("userId")?.Value, out var userId) ||
            !await users.RevokeBearerTokens(userId))
            return Unauthorized();
        return NoContent();
    }

    /// <summary>
    /// Alterar senha do usuário
    /// </summary>
    [AllowAnonymous]
    [HttpPost("update-password")]
    public async Task<ActionResult<MessageSuccessResponseModel>> Update([FromBody] UpdatePasswordDTO data, [FromServices] UpdatePasswordUseCase updatePasswordUseCase,
        [FromServices] PasswordResetSession resetSession)
    {
        var validator = new UpdatePasswordValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
            throw new ValidatorException(validationResult.ToString());
        if (!await resetSession.Validate(HttpContext, data.UserEmail))
            return Unauthorized(new { message = "Valide novamente o código de recuperação neste navegador." });
        var useCaseResult = await updatePasswordUseCase.Execute(data);

        if (useCaseResult.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return StatusCode(useCaseResult.ErrorDetails?.Status ?? 400, useCaseResult.ErrorDetails);
        }

        resetSession.Clear(HttpContext);
        return Ok(new MessageSuccessResponseModel("Senha alterada com sucesso"));
    }

    /// <summary>
    /// Criar nova senha do primeiro acesso de usuário Aluno
    /// </summary>
    [AllowAnonymous]
    [HttpPost("new-password")]
    public async Task<ActionResult<MessageSuccessResponseModel>> NewPassword([FromBody] NewPasswordDTO data, [FromServices] NewPasswordUseCase newPasswordUseCase)
    {
        var validator = new NewPasswordValidator();
        var validationResult = await validator.ValidateAsync(data);
        if (!validationResult.IsValid)
            throw new ValidatorException(validationResult.ToString());
        var useCaseResult = await newPasswordUseCase.Execute(data);

        if (useCaseResult.IsFailure)
        {
            // Construindo a URL dinamicamente
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            // Retornando erro apropriado
            return StatusCode(useCaseResult.ErrorDetails?.Status ?? 400, useCaseResult.ErrorDetails);
        }

        return Ok(new MessageSuccessResponseModel("Senha criada com sucesso"));
    }

    /// <summary>
    /// Inicia a autenticação OpenID Connect do Google.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("google")]
    public IActionResult GoogleLogin([FromServices] IConfiguration configuration)
    {
        var google = configuration.GetSection("GoogleAuth");
        var redirectUriValue = google["RedirectUri"];
        var frontendUrl = configuration["CORS_SETTINGS:URL_FRONT"];
        var redirectUriIsValid = Uri.TryCreate(redirectUriValue, UriKind.Absolute, out var redirectUri)
            && (redirectUri.Scheme == Uri.UriSchemeHttps || redirectUri.IsLoopback && redirectUri.Scheme == Uri.UriSchemeHttp)
            && string.IsNullOrEmpty(redirectUri.Query)
            && string.IsNullOrEmpty(redirectUri.Fragment);
        var frontendUriIsValid = Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri)
            && (frontendUri.Scheme == Uri.UriSchemeHttps || frontendUri.Scheme == Uri.UriSchemeHttp);
        var googleConfigured = !string.IsNullOrWhiteSpace(google["ClientId"])
            && !string.IsNullOrWhiteSpace(google["ClientSecret"])
            && redirectUriIsValid
            && frontendUriIsValid;

        if (!googleConfigured)
            return RedirectGoogleFailure(configuration, "unavailable");

        var completionPath = Url.Action(nameof(GoogleLoginComplete), "Auth");
        if (string.IsNullOrWhiteSpace(completionPath))
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Não foi possível iniciar o login com o Google." });

        return Challenge(new AuthenticationProperties { RedirectUri = completionPath },
            GoogleAuthenticationDefaults.Scheme);
    }

    /// <summary>
    /// Finaliza o callback OIDC, aplica a elegibilidade local e emite o JWT do sistema.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("google/complete")]
    public async Task<IActionResult> GoogleLoginComplete(
        [FromServices] GoogleLoginUseCase googleLoginUseCase,
        [FromServices] IConfiguration configuration,
        [FromServices] IBrowserSessionService sessions)
    {
        var ticket = await HttpContext.AuthenticateAsync(GoogleAuthenticationDefaults.ExternalCookieScheme);
        if (!ticket.Succeeded || ticket.Principal is null)
        {
            await HttpContext.SignOutAsync(GoogleAuthenticationDefaults.ExternalCookieScheme);
            return RedirectGoogleFailure(configuration, "failed");
        }

        var principal = ticket.Principal;
        var email = principal.FindFirst("email")?.Value
            ?? principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
            ?? string.Empty;
        var emailVerifiedValue = principal.FindFirst("email_verified")?.Value;
        var emailVerified = bool.TryParse(emailVerifiedValue, out var verified) && verified;
        var allowedDomains = configuration["GoogleAuth:AllowedDomains"]?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? Array.Empty<string>();

        var result = await googleLoginUseCase.Execute(
            new GoogleIdentityDTO(email, emailVerified), allowedDomains);
        await HttpContext.SignOutAsync(GoogleAuthenticationDefaults.ExternalCookieScheme);

        if (result.IsFailure)
            return RedirectGoogleFailure(configuration, "failed");
        var frontendUrl = configuration["CORS_SETTINGS:URL_FRONT"];
        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttps && frontendUri.Scheme != Uri.UriSchemeHttp))
        {
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Não foi possível concluir o login com o Google." });
        }

        if (await sessions.Issue(HttpContext, result.Data.AccessToken, frontendUri.Scheme == Uri.UriSchemeHttps) is null)
            return RedirectGoogleFailure(configuration, "failed");

        return Redirect(QueryHelpers.AddQueryString(frontendUri.AbsoluteUri, "googleLogin", "success"));
    }
    /// <summary>
    /// Realiza login no sistema para avaliador externo
    /// </summary>
    [AllowAnonymous]
    [HttpPost("banking-login")]
    public async Task<ActionResult<LoginResponseModel>> BankingLogin([FromBody] gestaotcc.WebApi.InputModel.BankingLoginInputModel data, [FromServices] BankingLoginUseCase bankingLoginUseCase)
    {
        if (string.IsNullOrWhiteSpace(data.Token) || data.Token.Length > 4096)
            return BadRequest(new { message = "Token não informado." });

        var useCaseResult = await bankingLoginUseCase.Execute(data.Token);

        if (!useCaseResult.IsSuccess)
        {
            var endpointUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host}{HttpContext.Request.Path}";
            useCaseResult.ErrorDetails!.Type = endpointUrl;

            return useCaseResult.ErrorDetails?.Status is 401
                ? Unauthorized(useCaseResult.ErrorDetails)
                : useCaseResult.ErrorDetails?.Status is 403
                ? Forbid()
                : NotFound(useCaseResult.ErrorDetails);
        }

        return Ok(new LoginResponseModel(useCaseResult.Data.AccessToken, useCaseResult.Data.IsDevTest, useCaseResult.Data.IsTempDevTestPassword));
    }

    private IActionResult RedirectGoogleFailure(IConfiguration configuration, string errorCode)
    {
        var frontendUrl = configuration["CORS_SETTINGS:URL_FRONT"];
        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttps && frontendUri.Scheme != Uri.UriSchemeHttp))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Não foi possível concluir o login com o Google." });
        }

        return Redirect(QueryHelpers.AddQueryString(frontendUri.AbsoluteUri, "googleError", errorCode));
    }
}
