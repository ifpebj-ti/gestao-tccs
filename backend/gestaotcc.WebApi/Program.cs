using FluentValidation;
using gestaotcc.Infra.Database;
using gestaotcc.Infra.Database.PostgresSql;
using gestaotcc.Infra.Gateways;
using gestaotcc.WebApi.Config;
using gestaotcc.WebApi.Middlewares;
using gestaotcc.WebApi.SchemaFilters;
using gestaotcc.WebApi.Validators.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var runDatabaseSetup = args.Contains("--migrate-and-seed", StringComparer.Ordinal);
var applicationArgs = args.Where(argument => argument != "--migrate-and-seed").ToArray();

if (runDatabaseSetup)
{
    await using var setupApp = Program.CreateDatabaseSetupApplication(applicationArgs);
    Program.MigrateAndSeed(setupApp);
}
else
{
    Program.CreateApplication(applicationArgs).Run();
}

internal partial class Program
{
    internal static WebApplication CreateApplication(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });

        builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
        var forwardedHeaders = TrustedProxy.FromConfiguration(builder.Configuration);

        if (builder.Environment.IsProduction() &&
            builder.Configuration["AllowedHosts"] is null or "" or "*" &&
            Uri.TryCreate(builder.Configuration["PublicApiUrl"], UriKind.Absolute, out var publicApi) &&
            publicApi.Scheme is "http" or "https")
        {
            builder.Configuration["AllowedHosts"] =
                $"{publicApi.IdnHost};backend;localhost;127.0.0.1;[::1]";
        }

        builder.Services.AddScoped<CriticalOperationAuditFilter>();
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add<PublicErrorResultFilter>();
            options.Filters.AddService<CriticalOperationAuditFilter>();
        }).ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = ApiErrors.InvalidModelState);

        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddProblemDetails();
        builder.Services.AddValidatorsFromAssemblyContaining<FindAllByFilterValidator>();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SchemaFilter<DateAndTimeOnlySchemaFilter>();
        });

        builder.Services.AddDbContextExtension(builder.Configuration);
        builder.Services.AddCorsExtension(builder.Configuration, builder.Environment);
        builder.Services.AddSwaggerExtension();
        builder.Services.AddIocDependencies();
        builder.Services.AddAuthenticationExtension(builder.Configuration);
        builder.Services.AddApiAuthorization();
        builder.Services.AddOwnPasswordRateLimit();
        builder.Services.AddDataProtection();
        builder.Services.AddScoped<PasswordResetSession>();
        builder.Host.AddSerilogExtension(builder.Configuration);
        builder.Services.AddHangfireExtension(builder.Configuration);
        builder.Services.AddOpenTelemetryExtension(builder.Environment, builder.Configuration);
        builder.Services.AddStorageExtension(builder.Configuration, builder.Environment);

        var app = builder.Build();

        if (forwardedHeaders is not null)
            app.UseForwardedHeaders(forwardedHeaders);

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<GlobalExceptionHandler>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHangfireExtension(app.Services);
        app.UseCors("CorsPolicy");
        app.UseHttpsRedirection();
        app.UseMiddleware<LogMiddleware>();
        var prometheusEndpoint = app.MapPrometheusScrapingEndpoint();
        if (app.Environment.IsDevelopment() &&
            builder.Configuration.GetValue<bool>("Prometheus:AllowAnonymousScrape"))
        {
            prometheusEndpoint.AllowAnonymous();
        }
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapControllers();

        return app;
    }

    internal static WebApplication CreateDatabaseSetupApplication(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(Program).Assembly.GetName().Name
        });

        builder.Services.AddDbContextExtension(builder.Configuration);
        return builder.Build();
    }

    internal static void MigrateAndSeed(WebApplication app)
    {
        app.Logger.LogInformation("Executando migrations e seed pelo comando controlado");

        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        dbContext.Database.Migrate();

        var seedDevelopmentUsers =
            app.Environment.IsDevelopment() &&
            app.Configuration.GetValue<bool>("DevelopmentSeed:Enabled");

        var additionalDevelopmentAdminUsers = seedDevelopmentUsers
            ? Math.Clamp(app.Configuration.GetValue<int>("DevelopmentSeed:AdditionalAdminUsers"), 0, 100)
            : 0;

        DbInitializer.Initialize(
            dbContext,
            new BcryptGateway(),
            seedDevelopmentUsers,
            additionalDevelopmentAdminUsers,
            app.Configuration["DevelopmentSeed:Password"]);
    }
}
