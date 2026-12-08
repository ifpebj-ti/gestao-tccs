using System.Text;
using gestaotcc.WebApi.Config;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using gestaotcc.Application.Gateways;
using gestaotcc.Infra.Security;

namespace gestaotcc.WebApi.Config;

public static class AuthenticationExtension
{
    public static void AddAuthenticationExtension(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = configuration.GetSection("JWT_SETTINGS");
        var key = jwtSettings.GetValue<string>("TOKEN_KEY");

        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32 ||
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) == "5040FF848041B243F0FDE6B2D7738983B6873717895E0EE5557F87F689B4CEDC")
            throw new InvalidOperationException("Configure JWT_SETTINGS__TOKEN_KEY com pelo menos 32 bytes.");

        var googleSettings = configuration.GetSection("GoogleAuth");
        var clientId = googleSettings.GetValue<string>("ClientId") ?? string.Empty;
        var clientSecret = googleSettings.GetValue<string>("ClientSecret") ?? string.Empty;
        var configuredRedirectUri = googleSettings.GetValue<string>("RedirectUri");
        var callbackPath = new PathString("/api/Auth/google/callback");

        if (Uri.TryCreate(configuredRedirectUri, UriKind.Absolute, out var redirectUri))
            callbackPath = new PathString(redirectUri.AbsolutePath);

        services.AddScoped<GoogleOpenIdConnectEvents>();
        services.AddScoped<IBrowserSessionService, BrowserSessionService>();
        var authBuilder = services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(x =>
        {
            x.RequireHttpsMetadata = true;
            x.SaveToken = false;
            x.IncludeErrorDetails = false;
            x.Events = new JwtBearerEvents
            {
                OnMessageReceived = async context =>
                {
                    var sessions = context.HttpContext.RequestServices.GetRequiredService<IBrowserSessionService>();
                    if (await sessions.Authenticate(context.HttpContext) is { } principal)
                    {
                        context.Principal = principal;
                        context.Success();
                    }
                    else if (BrowserSessionService.IsBrowserRequest(context.HttpContext))
                    {
                        context.NoResult();
                    }
                },
                OnTokenValidated = async context =>
                {
                    if (!long.TryParse(context.Principal?.FindFirst("userId")?.Value, out var userId) || userId <= 0)
                    { context.Fail("Sessão inválida."); return; }
                    var users = context.HttpContext.RequestServices.GetRequiredService<IUserGateway>();
                    var user = await users.FindById(userId);
                    var stamp = context.Principal?.FindFirst("securityStamp")?.Value;
                    var tokenVersion = context.Principal?.FindFirst("bearerTokenVersion")?.Value;
                    if (user is null || user.Status != "ACTIVE" || stamp is null || stamp.Length != 64 ||
                        !int.TryParse(tokenVersion, out var parsedTokenVersion) || parsedTokenVersion != user.BearerTokenVersion ||
                        context.Principal?.FindFirst("campiCourseId")?.Value != (user.CampiCourseId?.ToString() ?? "") ||
                        !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stamp),
                            Encoding.ASCII.GetBytes(AccessTokenStamp.Create(user.Id, user.Password, key))))
                    { context.Fail("Sessão inválida."); return; }
                    var currentRoles = user.Profile.Select(profile => profile.Role).Distinct().OrderBy(role => role, StringComparer.Ordinal);
                    var tokenRoles = context.Principal!.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct().OrderBy(role => role, StringComparer.Ordinal);
                    if (!currentRoles.SequenceEqual(tokenRoles)) context.Fail("Sessão inválida.");
                }
            };
            x.TokenValidationParameters = new TokenValidationParameters()
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero, // Garante que a expiração seja aplicada imediatamente
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.GetValue<string>("ISSUER") ?? "gradusflow",
                ValidateAudience = true,
                ValidAudience = jwtSettings.GetValue<string>("AUDIENCE") ?? "gradusflow.web"
            };
        })
        .AddCookie(GoogleAuthenticationDefaults.ExternalCookieScheme, options =>
        {
            options.Cookie.Name = GoogleAuthenticationDefaults.ExternalCookieName;
            options.Cookie.Path = "/api/Auth/google";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            options.SlidingExpiration = false;
        });

        if (!string.IsNullOrWhiteSpace(clientId))
        {
            authBuilder.AddOpenIdConnect(GoogleAuthenticationDefaults.Scheme, options =>
            {
                options.Authority = "https://accounts.google.com";
                options.ClientId = clientId;
                options.ClientSecret = clientSecret;
                options.CallbackPath = callbackPath;
                options.SignInScheme = GoogleAuthenticationDefaults.ExternalCookieScheme;
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.SaveTokens = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.RequireHttpsMetadata = true;
                options.ProtocolValidator.RequireNonce = true;
                options.Scope.Add("email");
                options.Scope.Add("profile");
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    ValidateIssuer = true,
                    ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
                    ValidateAudience = true,
                    ValidAudience = clientId,
                    ValidateLifetime = true,
                    NameClaimType = "name"
                };
                options.EventsType = typeof(GoogleOpenIdConnectEvents);
            });
        }
    }
}
