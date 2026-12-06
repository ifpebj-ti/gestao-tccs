using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using gestaotcc.Domain.Dtos.AccessCode;
using gestaotcc.Domain.Dtos.Auth;
using gestaotcc.Domain.Dtos.Tcc;
using gestaotcc.Domain.Dtos.User;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;

namespace gestaotcc.WebApi.Config;

internal sealed class PublicAuthAccountRateLimitFilter(PartitionedRateLimiter<string> limiter) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        if (policy == "public-auth")
        {
            var email = context.ActionArguments.Values.Select(AccountEmail).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            if (email is { Length: <= 254 })
            {
                var account = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant())));
                using var lease = limiter.AttemptAcquire(account);
                if (!lease.IsAcquired)
                {
                    context.HttpContext.Response.Headers.RetryAfter = "60";
                    context.Result = new StatusCodeResult(StatusCodes.Status429TooManyRequests);
                    return;
                }
            }
        }

        await next();
    }

    private static string? AccountEmail(object? value) => value switch
    {
        LoginDTO login => login.Email,
        NewPasswordDTO account => account.Email,
        UpdatePasswordDTO account => account.UserEmail,
        VerifyAccessCodeDTO code => code.UserEmail,
        ResendAccessCodeDTO code => code.UserEmail,
        SendStudentVerificationCodeDTO code => code.UserEmail,
        VerifyCodeInviteTccDTO code => code.UserEmail,
        AutoRegisterDTO account => account.Email,
        _ => null
    };
}
