using System.Security.Cryptography;
using gestaotcc.Domain.Entities.TccInvite;
using Microsoft.AspNetCore.DataProtection;

namespace gestaotcc.WebApi.Config;

public sealed class RegistrationProof(IDataProtectionProvider provider, IWebHostEnvironment environment)
{
    public const string CookieName = "gradus-registration-proof";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly ITimeLimitedDataProtector protector = provider
        .CreateProtector("Gradus.RegistrationProof.v1").ToTimeLimitedDataProtector();

    public void Issue(HttpContext context, TccInviteEntity invitation)
    {
        var expiration = new DateTimeOffset(invitation.ExpirationDate.ToUniversalTime());
        var remaining = expiration - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero) return;
        var duration = remaining < Lifetime ? remaining : Lifetime;
        context.Response.Cookies.Append(CookieName, protector.Protect(Fingerprint(invitation), duration),
            Options(context, duration));
    }

    public string? Read(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var token) || token.Length > 2048) return null;
        try { return protector.Unprotect(token); }
        catch (CryptographicException) { return null; }
    }

    public static bool Matches(string proof, TccInviteEntity invitation) => proof == Fingerprint(invitation);

    public void Clear(HttpContext context) => context.Response.Cookies.Delete(CookieName, Options(context, null));

    private static string Fingerprint(TccInviteEntity invitation) =>
        $"{invitation.Id}:{invitation.Email.Trim().ToLowerInvariant()}:{invitation.Code}";

    private CookieOptions Options(HttpContext context, TimeSpan? maxAge) => new()
    {
        HttpOnly = true, Secure = !environment.IsDevelopment() || context.Request.IsHttps,
        SameSite = SameSiteMode.Strict, Path = context.Request.PathBase.Value + "/api/User/autoregister",
        IsEssential = true, MaxAge = maxAge
    };
}
