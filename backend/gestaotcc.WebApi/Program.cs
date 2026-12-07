using FluentValidation;
using gestaotcc.Infra.Database;
using gestaotcc.Infra.Database.PostgresSql;
using gestaotcc.Infra.Gateways;
using gestaotcc.WebApi.Config;
using gestaotcc.WebApi.Middlewares;
using gestaotcc.WebApi.SchemaFilters;
using gestaotcc.WebApi.Validators.User;
using Microsoft.EntityFrameworkCore;
using Serilog;

Program.CreateApplication(args).Run();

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
        if (builder.Environment.IsProduction() && builder.Configuration["AllowedHosts"] is null or "" or "*" &&
            Uri.TryCreate(builder.Configuration["PublicApiUrl"], UriKind.Absolute, out var publicApi) &&
            publicApi.Scheme is "http" or "https")
        {
            builder.Configuration["AllowedHosts"] = $"{publicApi.IdnHost};backend;localhost;127.0.0.1;[::1]";
        }

        // Add services to the container.

        builder.Services.AddScoped<CriticalOperationAuditFilter>();
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add<PublicErrorResultFilter>();
            options.Filters.AddService<CriticalOperationAuditFilter>();
        }).ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = ApiErrors.InvalidModelState);
        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddProblemDetails();
        builder.Services.AddValidatorsFromAssemblyContaining<FindAllByFilterValidator>();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SchemaFilter<DateAndTimeOnlySchemaFilter>(); // Filtro de esquema personalizado para os tipos de dateOnly e TimeOnly
        });

        // Extension methods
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

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        // Carregar migrations e Seeds
        Log.Information("Executando Migrations");
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Database.Migrate();
        var seedDevelopmentUsers = app.Environment.IsDevelopment() &&
            builder.Configuration.GetValue<bool>("DevelopmentSeed:Enabled");
        DbInitializer.Initialize(dbContext, new BcryptGateway(), seedDevelopmentUsers);

        app.UseHangfireExtension(app.Services);

        app.UseCors("CorsPolicy");

        app.UseHttpsRedirection();

        // Middlewares
        app.UseMiddleware<LogMiddleware>();

        app.MapPrometheusScrapingEndpoint();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapControllers();

        return app;
    }
}
