using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Entities.User;
using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace gestaotcc.WebApi.Config;

public interface IBrowserSessionService
{
    Task<string?> Issue(HttpContext context, string accessToken, bool secure = false);
    Task<ClaimsPrincipal?> Authenticate(HttpContext context);
    Task Revoke(HttpContext context);
}

public sealed class BrowserSessionService(AppDbContext database, IUserGateway users, IWebHostEnvironment environment)
    : IBrowserSessionService
{
    public const string CookieName = "gradus-session";
    public const string RequestHeader = "X-Gradus-Browser";
    private const string ExpiryClaim = "browser_expires";
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromHours(8);

    public static bool IsBrowserRequest(HttpContext context) => context.Request.Headers[RequestHeader] == "1";

    public async Task<string?> Issue(HttpContext context, string accessToken, bool secure = false)
    {
        // Only a JWT just issued internally by a successful login reaches this method.
        var issuedJwt = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        if (!long.TryParse(issuedJwt.Claims.FirstOrDefault(claim => claim.Type == "userId")?.Value, out var userId) ||
            await users.FindById(userId) is not { Status: "ACTIVE" } user)
            return null;

        var now = DateTimeOffset.UtcNow;
        var expires = now + MaximumLifetime;
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await RevokeStoredSession(context);
        await database.BrowserSessions.Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(context.RequestAborted);
        database.BrowserSessions.Add(new()
        {
            TokenHash = Hash(token), UserId = user.Id, AccountStamp = Stamp(user),
            IdleUntil = now + IdleLifetime, ExpiresAt = expires
        });
        await database.SaveChangesAsync(context.RequestAborted);
        var options = Options(context, secure);
        options.MaxAge = MaximumLifetime;
        context.Response.Cookies.Append(CookieName, token, options);
        return Display(Principal(user, expires));
    }

    public async Task<ClaimsPrincipal?> Authenticate(HttpContext context)
    {
        if (!TryGetHash(context, out var hash)) return null;
        var now = DateTimeOffset.UtcNow;
        var active = database.BrowserSessions.Where(session => session.TokenHash == hash &&
            session.IdleUntil > now && session.ExpiresAt > now);
        var stored = await active.AsNoTracking().SingleOrDefaultAsync(context.RequestAborted);
        if (stored is null || await users.FindById(stored.UserId) is not { Status: "ACTIVE" } user ||
            !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored.AccountStamp), Encoding.ASCII.GetBytes(Stamp(user))))
            return null;

        // The custom header protects cookie requests from CSRF after the credential has been validated.
        if (!IsBrowserRequest(context)) return null;

        var idleUntil = now + IdleLifetime < stored.ExpiresAt ? now + IdleLifetime : stored.ExpiresAt;
        if (idleUntil - stored.IdleUntil >= TimeSpan.FromMinutes(2))
            await active.Where(session => session.IdleUntil < idleUntil)
                .ExecuteUpdateAsync(update => update.SetProperty(session => session.IdleUntil, idleUntil), context.RequestAborted);

        return Principal(user, stored.ExpiresAt);
    }

    public async Task Revoke(HttpContext context)
    {
        await RevokeStoredSession(context);
        context.Response.Cookies.Delete(CookieName, Options(context, false));
    }

    private async Task RevokeStoredSession(HttpContext context)
    {
        if (TryGetHash(context, out var hash))
            await database.BrowserSessions.Where(session => session.TokenHash == hash).ExecuteDeleteAsync(context.RequestAborted);
    }

    private CookieOptions Options(HttpContext context, bool secure) => new()
    {
        HttpOnly = true, Secure = secure || context.Request.IsHttps || !environment.IsDevelopment(),
        SameSite = SameSiteMode.Lax, Path = context.Request.PathBase.Value + "/api", IsEssential = true
    };

    private static bool TryGetHash(HttpContext context, out string hash)
    {
        hash = string.Empty;
        if (!context.Request.Cookies.TryGetValue(CookieName, out var token) || token.Length != 64) return false;
        hash = Hash(token);
        return true;
    }

    private static string Stamp(UserEntity user) => Hash($"{user.Id}:{user.Password}:{user.CampiCourseId}:{string.Join(',', user.Profile.Select(profile => profile.Role).Order(StringComparer.Ordinal))}");

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static ClaimsPrincipal Principal(UserEntity user, DateTimeOffset expires) => new(new ClaimsIdentity(
        new[] { new Claim("userId", user.Id.ToString()), new Claim(ClaimTypes.Name, user.Name),
            new Claim("campiCourseId", user.CampiCourseId?.ToString() ?? string.Empty), new Claim(ExpiryClaim, expires.ToUnixTimeSeconds().ToString()) }
        .Concat(user.Profile.Select(profile => new Claim(ClaimTypes.Role, profile.Role))), "GradusBrowser"));

    public static string Display(ClaimsPrincipal user) => $"ui.{Base64UrlEncoder.Encode(JsonSerializer.Serialize(new
    {
        userId = user.FindFirstValue("userId"), unique_name = user.Identity?.Name,
        campiCourseId = user.FindFirstValue("campiCourseId"), role = user.FindAll(ClaimTypes.Role).Select(claim => claim.Value),
        exp = long.Parse(user.FindFirstValue(ExpiryClaim)!)
    }))}.";
}
