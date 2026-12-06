using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace gestaotcc.WebApi.Config;

public static class OwnPasswordRateLimitExtensions
{
    public static IServiceCollection AddOwnPasswordRateLimit(this IServiceCollection services)
    {
        services.AddSingleton(_ => PartitionedRateLimiter.Create<string, string>(account =>
            RateLimitPartition.GetFixedWindowLimiter(account,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
        services.Configure<MvcOptions>(options => options.Filters.Add<PublicAuthAccountRateLimitFilter>());
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask;
            };
            options.AddPolicy("own-password", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("userId")?.Value ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("public-auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.User.Identity?.IsAuthenticated == true && context.User.FindFirst("userId")?.Value is { } userId
                    ? RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 240, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                    })
                    : RateLimitPartition.GetNoLimiter("anonymous"));
        });
    }
}
