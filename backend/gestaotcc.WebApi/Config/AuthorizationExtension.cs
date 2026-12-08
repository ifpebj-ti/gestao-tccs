using Microsoft.AspNetCore.Authorization;

namespace gestaotcc.WebApi.Config;

public static class AuthorizationExtension
{
    public static IServiceCollection AddApiAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }
}
