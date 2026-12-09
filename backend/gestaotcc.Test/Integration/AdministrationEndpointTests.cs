using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Amazon.S3;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Errors;
using gestaotcc.Infra.Database.PostgresSql;
using gestaotcc.Infra.Gateways;
using gestaotcc.WebApi.Config;
using gestaotcc.WebApi.Controllers;
using gestaotcc.WebApi.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace gestaotcc.Test.Integration;

// HTTP, autenticação JWT, controllers, use cases e SQL reais; e-mail e S3 não saem do processo.
public class AdministrationEndpointTests : IAsyncLifetime
{
    private readonly CatalogPostgresTests database = new();
    private WebApplication app = null!;
    private HttpClient client = null!;
    private long adminId, studentId;
    private IConfiguration configuration = null!;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GRADUS_PROPOSAL_TEST_DATABASE"))) return;
        await database.InitializeAsync();
        await using (var db = database.Context())
        {
            DbInitializer.Initialize(db, new BcryptGateway(), seedDevelopmentUsers: true);
            adminId = (await db.Users.SingleAsync(u => u.Email == "dev-test@ifpe.edu.br")).Id;
            studentId = (await db.Users.SingleAsync(u => u.Email == "aluna@discente.ifpe.edu.br")).Id;
        }
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JWT_SETTINGS:TOKEN_KEY"] = "synthetic-integration-key-at-least-32-bytes",
            ["JWT_SETTINGS:ACCESSTOKEN_EXPIRATION_TIME"] = "1",
            ["COMBINATION_STRING_FOR_ACCESSCODE"] = "ABC234",
            ["STORAGE_SETTINGS:BUCKET_NAME"] = "test-only"
        });
        configuration = builder.Configuration;
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddScoped(_ => database.Context());
        builder.Services.AddIocDependencies();
        var email = Substitute.For<IEmailGateway>();
        email.Send(Arg.Any<SendEmailDTO>()).Returns(ResultPattern<bool>.SuccessResult(true));
        builder.Services.AddSingleton(email);
        builder.Services.AddSingleton(Substitute.For<IStorageGateway>());
        builder.Services.AddSingleton(Substitute.For<IAmazonS3>());
        builder.Services.AddSingleton(Substitute.For<Hangfire.IBackgroundJobClient>());
        builder.Services.AddAuthenticationExtension(builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddOwnPasswordRateLimit();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddScoped<PasswordResetSession>();
        builder.Services.AddControllers().AddApplicationPart(typeof(UserController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerExtension();
        app = builder.Build();
        app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor });
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<GlobalExceptionHandler>();
        app.UseSwagger(); // Somente este host de teste expõe o contrato OpenAPI em Production.
        app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (app != null) await app.DisposeAsync();
        await database.DisposeAsync();
    }

    private async Task Authenticate(long id)
    {
        await using var db = database.Context();
        var user = await new UserGateway(db).FindById(id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new TokenGateway(configuration).CreateAccessToken(user!));
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [ProposalPostgresFact]
    public async Task BrowserSessionRenewsWhileActiveAndLogoutRevokesTheCookie()
    {
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? cookie = null, bool browser = true)
        {
            using var request = new HttpRequestMessage(method, path);
            if (browser) request.Headers.Add(BrowserSessionService.RequestHeader, "1");
            if (cookie is not null) request.Headers.Add("Cookie", cookie);
            if (path is "/api/Auth/login" or "/api/Auth/session/login")
                request.Content = JsonContent.Create(new { email = "dev-test@ifpe.edu.br", password = "Senha@123" });
            return await client.SendAsync(request);
        }

        using var apiLogin = await Send(HttpMethod.Post, "/api/Auth/login");
        var apiBody = await Json(apiLogin);
        Assert.False(string.IsNullOrWhiteSpace(apiBody.GetProperty("accessToken").GetString()));
        Assert.False(apiBody.TryGetProperty("session", out _));
        Assert.False(apiLogin.Headers.Contains("Set-Cookie"));

        using var login = await Send(HttpMethod.Post, "/api/Auth/session/login", browser: false);
        var body = await Json(login);
        Assert.False(body.TryGetProperty("accessToken", out _));
        Assert.StartsWith("ui.", body.GetProperty("session").GetString());
        var setCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        var cookie = setCookie.Split(';')[0];

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/Home", cookie, browser: false)).StatusCode);
        var shortly = DateTimeOffset.UtcNow.AddMinutes(3);
        await using (var db = database.Context())
        {
            var stored = await db.BrowserSessions.SingleAsync();
            Assert.DoesNotContain(stored.TokenHash, cookie);
            stored.IdleUntil = shortly;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/Home")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/Home", cookie, browser: false)).StatusCode);
        await using (var db = database.Context())
            Assert.True((await db.BrowserSessions.SingleAsync()).IdleUntil <= shortly);

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/Home", cookie)).StatusCode);
        await using (var db = database.Context())
            Assert.True((await db.BrowserSessions.SingleAsync()).IdleUntil > shortly.AddMinutes(20));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/Auth/logout", cookie, browser: false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/Auth/session", cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, "/api/Auth/logout", cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/Home", cookie)).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task CatalogReadsRequireTheCorrectRolesAndPublicCatalogRemainsAvailable()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Campi/all")).StatusCode);
        Assert.NotEmpty((await Json(await client.GetAsync("/api/Campi/public/all"))).EnumerateArray());
        Assert.Equal(22, (await Json(await client.GetAsync("/api/Campi/public/courses"))).GetArrayLength());
        await Authenticate(studentId);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/Campi/all")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/User/filter?profile=STUDENT")).StatusCode);
        Assert.NotEmpty((await Json(await client.GetAsync("/api/Campi/all/courses"))).EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Campi", new { name = "Tentativa", city = "Teste" })).StatusCode);
        await Authenticate(adminId);
        Assert.Equal(11, (await Json(await client.GetAsync("/api/Campi/all"))).GetArrayLength());
        Assert.Equal(7, (await Json(await client.GetAsync("/api/Profile"))).GetArrayLength());
    }

    [ProposalPostgresFact]
    public async Task AdvisorDirectoryIsScopedAndAdminCanUseAnotherCourse()
    {
        long ownScope;
        long otherScope;
        await using (var db = database.Context())
        {
            ownScope = (await db.Users.SingleAsync(user => user.Id == studentId)).CampiCourseId!.Value;
            otherScope = (await db.CampiCourses.FirstAsync(scope => scope.Id != ownScope)).Id;
        }

        await Authenticate(studentId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/User/available-advisors/{ownScope}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/User/available-advisors/{otherScope}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/available-advisors/0")).StatusCode);

        await Authenticate(adminId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/User/available-advisors/{otherScope}")).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task UnsupportedApiMethodOmitsAllowForAnonymousAndAuthenticatedCallers()
    {
        using var anonymous = await client.PutAsJsonAsync("/api/Campi/public/all", new { });
        Assert.Equal(HttpStatusCode.NotFound, anonymous.StatusCode);
        Assert.Empty(anonymous.Content.Headers.Allow);

        await Authenticate(adminId);
        using var authenticated = await client.PutAsJsonAsync("/api/Campi/public/all", new { });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, authenticated.StatusCode);
        Assert.Empty(authenticated.Content.Headers.Allow);
    }

    [ProposalPostgresFact]
    public async Task CatalogWritesRejectInvalidInputDuplicatesAndMissingCampus()
    {
        await Authenticate(adminId);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Campi", new { name = "  ", city = "Cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Campi", new { name = new string('X', 101), city = "Cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Campi", new { name = " Campus Sintético ", city = " Cidade " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Campi", new { name = "campus sintético", city = "Outra cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/Campi/999999", new { name = "Campus", city = "Cidade" })).StatusCode);

        long campusId;
        await using (var db = database.Context())
        {
            var campus = await db.Campi.SingleAsync(item => item.Name == "Campus Sintético");
            Assert.Equal("Cidade", campus.City);
            campusId = campus.Id;
        }
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/Campi/{campusId}", new { name = "campus sintético", city = "Cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/Campi/{campusId}", new { name = "Campus sem cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso sem campus", level = "Superior", campiId = 999999 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso sintético", level = " ", campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Course", new { name = new string('X', 51), level = "Superior", campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso com nível longo", level = new string('X', 1001), campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso sintético", level = " Superior ", campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Course", new { name = " CURSO SINTÉTICO ", level = "Superior", campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/Course/999999", new { name = "Curso", level = "Superior" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso alternativo", level = "Superior", campiId = campusId })).StatusCode);

        long alternateId, otherCampusId;
        await using (var db = database.Context())
        {
            alternateId = (await db.Courses.SingleAsync(item => item.Name == "Curso alternativo")).Id;
            otherCampusId = (await db.Campi.FirstAsync(item => item.Id != campusId)).Id;
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/Course/{alternateId}", new { name = "Curso sem nível" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/Course/{alternateId}", new { name = " CURSO SINTÉTICO ", level = "Superior" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso Sintético", level = "Superior", campiId = otherCampusId })).StatusCode);

        await using var verify = database.Context();
        Assert.False(await verify.Courses.AnyAsync(item => item.Name == "Curso sem campus"));
        var course = await verify.Courses.Include(item => item.CampiCourses).SingleAsync(item => item.Name == "Curso sintético");
        Assert.Equal("Superior", course.Level);
        Assert.Equal(campusId, Assert.Single(course.CampiCourses).CampiId);
        Assert.Equal("Curso alternativo", (await verify.Courses.FindAsync(alternateId))!.Name);
        var update = await verify.AuditEvents.SingleAsync(item => item.Action == "UPDATE_CAMPI");
        Assert.Equal(adminId.ToString(), update.ActorId);
        Assert.Equal(campusId.ToString(), update.TargetId);
        Assert.False(string.IsNullOrWhiteSpace(update.CorrelationId));
        using var previous = JsonDocument.Parse(update.PreviousStateJson!);
        using var current = JsonDocument.Parse(update.NewStateJson!);
        Assert.Equal("Campus Sintético", previous.RootElement.GetProperty("name").GetString());
        Assert.Equal("campus sintético", current.RootElement.GetProperty("name").GetString());
        Assert.Equal(3, await verify.AuditEvents.CountAsync(item => item.Action == "CREATE_COURSE"));
    }

    [ProposalPostgresFact]
    public async Task ConcurrentCatalogCreatesAcceptOnlyOneNameInTheSameCampus()
    {
        await Authenticate(adminId);
        await using var db = database.Context();
        var campusId = (await db.Campi.FirstAsync()).Id;
        using var firstRequest = JsonContent.Create(new { name = "Curso simultâneo", level = "Superior", campiId = campusId });
        using var secondRequest = JsonContent.Create(new { name = " CURSO SIMULTÂNEO ", level = "Superior", campiId = campusId });
        var responses = await Task.WhenAll(client.PostAsync("/api/Course", firstRequest), client.PostAsync("/api/Course", secondRequest));
        using var first = responses[0];
        using var second = responses[1];
        Assert.Contains(HttpStatusCode.OK, responses.Select(response => response.StatusCode));
        Assert.Contains(HttpStatusCode.Conflict, responses.Select(response => response.StatusCode));
        Assert.Equal(1, await db.AuditEvents.CountAsync(item => item.Action == "CREATE_COURSE"));
    }

    [ProposalPostgresFact]
    public async Task AdminCanManageCampusesCoursesAndSemestersThroughHttp()
    {
        await Authenticate(adminId);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Campi", new { name = "Campus HTTP", city = "Cidade" })).StatusCode);
        long campusId;
        await using (var db = database.Context()) campusId = (await db.Campi.SingleAsync(c => c.Name == "Campus HTTP")).Id;
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/Campi/{campusId}", new { name = "Campus editado", city = "Outra cidade" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Course", new { name = "Curso HTTP", level = "Superior", campiId = campusId })).StatusCode);
        long courseId;
        await using (var db = database.Context()) courseId = (await db.Courses.SingleAsync(c => c.Name == "Curso HTTP")).Id;
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/Course/{courseId}", new { name = "Curso editado", level = "Tecnólogo", campiId = campusId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/Campi/{campusId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/Campi/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/Course/999999")).StatusCode);
        long linkedCourseId;
        await using (var db = database.Context()) linkedCourseId = (await db.Users.Include(u => u.CampiCourse).FirstAsync(u => u.CampiCourse != null)).CampiCourse!.CourseId;
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/Course/{linkedCourseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/Course/{courseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/Campi/{campusId}")).StatusCode);
        var semester = new { name = "2026.2", startDate = "2026-07-01T00:00:00Z", endDate = "2026-12-31T00:00:00Z", isActive = true };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Semester", new { name = "", startDate = "2026-07-01T00:00:00Z", endDate = "2026-06-01T00:00:00Z", isActive = true })).StatusCode);
        var created = await Json(await client.PostAsJsonAsync("/api/Semester", semester));
        var semesterId = created.GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Semester", new { name = "2026.2", startDate = "2026-07-01T00:00:00Z", endDate = "2026-12-31T00:00:00Z", isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Semester", new { name = "2027.1", startDate = "2027-02-01T00:00:00Z", endDate = "2027-06-30T00:00:00Z", isActive = true })).StatusCode);
        Assert.Single((await Json(await client.GetAsync("/api/Semester/all"))).EnumerateArray());
        Assert.Single((await Json(await client.GetAsync("/api/Semester/active"))).EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/Semester/{semesterId}", semester)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/Semester/{semesterId}", new { name = new string('X', 51), startDate = "2026-07-01T00:00:00Z", endDate = "2026-12-31T00:00:00Z", isActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/Semester/{semesterId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/Semester/999999")).StatusCode);
        Assert.Equal(0, (await Json(await client.GetAsync("/api/Semester/active"))).GetArrayLength());
    }

    [ProposalPostgresFact]
    public async Task UserReadsMapPublicFieldsWithoutPasswordAndRevocationTakesEffectImmediately()
    {
        await Authenticate(adminId);
        var response = await client.GetAsync($"/api/User/{studentId}");
        var user = await Json(response);
        Assert.Equal(studentId, user.GetProperty("id").GetInt64());
        Assert.True(!user.TryGetProperty("password", out var password) || password.ValueKind == JsonValueKind.Null || password.GetString() == "");
        Assert.False(user.TryGetProperty("accessCode", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/User/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/User/all?pageNumber=1&pageSize=1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/User/filter?profile=STUDENT")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/User/available-advisors/22")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/User/email?email=aluna%40discente.ifpe.edu.br")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/User/email?email=missing%40example.com")).StatusCode);
        await using (var db = database.Context())
        {
            var admin = await db.Users.SingleAsync(u => u.Id == adminId);
            admin.Password = "changed-hash"; await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/User/all")).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task ProposalCanBeRejectedReformulatedApprovedAndUploadedWithRoleChecks()
    {
        long advisorId;
        await using (var db = database.Context())
        {
            var teacher = new gestaotcc.Domain.Entities.User.UserEntity
            { Name = "Docente sintético", Email = "docente@teste.ifpe.edu.br", Status = "ACTIVE", Password = "test-hash",
                CampiCourseId = 22, Profile = [await db.Profiles.SingleAsync(p => p.Role == "ADVISOR")] };
            db.Users.Add(teacher);
            db.Semesters.Add(new() { Name = "2026.2", IsActive = true, StartDate = DateTime.UtcNow.AddMonths(-1), EndDate = DateTime.UtcNow.AddMonths(1) });
            await db.SaveChangesAsync(); advisorId = teacher.Id;
        }
        await Authenticate(studentId);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Tcc/proposal", new { title = "", summary = "", advisorId })).StatusCode);
        var proposal = new { title = "Segurança do fluxo de TCC", summary = "Proposta sintética para verificar a integração HTTP e a autorização.", advisorId };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Tcc/proposal", proposal)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Tcc/proposal", proposal)).StatusCode);
        long tccId;
        await using (var db = database.Context()) tccId = (await db.Tccs.SingleAsync()).Id;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/Tcc?tccId={tccId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/Tcc/workflow?tccId={tccId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync($"/api/Tcc/{tccId}/approve-proposal", new { })).StatusCode);
        await Authenticate(advisorId);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/Tcc/{tccId}/reject-proposal", new { reason = "Detalhar a metodologia antes de aprovar a proposta." })).StatusCode);
        await Authenticate(studentId);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/Tcc/{tccId}/reformulate-proposal", proposal)).StatusCode);
        await Authenticate(advisorId);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync($"/api/Tcc/{tccId}/approve-proposal", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync($"/api/Tcc/{tccId}/approve-proposal", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/Tcc/{tccId}", new { title = "Título revisado", summary = "Resumo revisado pelo orientador" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/Tcc/filter")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync($"/api/Tcc/advisor-change?tccId={tccId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/Signature/pending?userId={advisorId}")).StatusCode);
        await Authenticate(studentId);
        using (var invalid = new MultipartFormDataContent())
        {
            var content = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<script>invalid</script>"));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf"); invalid.Add(content, "file", "fake.pdf");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/Tcc/{tccId}/upload-file", invalid)).StatusCode);
        }
        using (var valid = new MultipartFormDataContent())
        {
            var content = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("%PDF-1.7\nsynthetic\n%%EOF\n"));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf"); valid.Add(content, "file", "monografia.pdf");
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/Tcc/{tccId}/upload-file", valid)).StatusCode);
        }
        await using (var db = database.Context())
        {
            var tcc = await db.Tccs.SingleAsync();
            Assert.Equal("IN_PROGRESS", tcc.Status);
            Assert.StartsWith($"filled/tcc_{tccId}_", tcc.TccFile);
            Assert.NotEmpty(await db.Documents.Where(d => d.TccId == tccId).ToListAsync());
        }
    }

    [ProposalPostgresFact]
    public async Task AdministrativeUserCreationAndUpdateValidateInputAndPersistOnlyValidChanges()
    {
        await Authenticate(adminId);
        var user = new { name = "Pessoa cadastrada", email = "cadastro@discente.ifpe.edu.br", registration = "2026001",
            cpf = "123.456.789-09", siape = "12345", profile = new[] { "STUDENT" }, phone = "81999991234",
            userClass = "2026", shift = 1, titration = "Graduação", courseId = 22, campusId = 11 };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/User", user with { name = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/User", user)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/User", user)).StatusCode);
        long id;
        await using (var db = database.Context())
        {
            var created = await db.Users.SingleAsync(u => u.Email == user.email);
            id = created.Id;
            Assert.Equal("FIRST_ACCESS", created.Status);
            Assert.StartsWith("$2", created.Password);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Auth/login", new { email = user.email, password = "Wrong!234" })).StatusCode);
        var update = new { id, name = "Pessoa atualizada", user.email, user.registration, user.cpf, user.siape, user.phone,
            user.userClass, user.shift, user.titration, user.profile, status = "ACTIVE", campiId = 11, courseId = 22 };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/User", update with { status = "INVALID" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/User", update)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Auth/login", new { email = user.email, password = "Wrong!234" })).StatusCode);
        var result = await Json(await client.GetAsync($"/api/User/{id}"));
        Assert.Equal("Pessoa atualizada", result.GetProperty("name").GetString());
        Assert.Equal("ACTIVE", result.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/User", update with { id = 999999L })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/User", user with { email = "spoof@evilifpe.edu.br" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/User", update with { email = "spoof@evilifpe.edu.br" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync("/api/User", update with { email = "ALUNA@DISCENTE.IFPE.EDU.BR" })).StatusCode);

        var apexUser = user with { email = "servidor.apice@ifpe.edu.br", cpf = "321.654.987-00", registration = "2026099" };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/User", apexUser)).StatusCode);
        long apexId;
        await using (var db = database.Context())
        {
            apexId = (await db.Users.SingleAsync(u => u.Email == apexUser.email)).Id;
            await Assert.ThrowsAsync<gestaotcc.Domain.Exceptions.DuplicateEmailException>(() =>
                new UserGateway(db).Save(new gestaotcc.Domain.Entities.User.UserEntity
                {
                    Name = "Duplicado case", Email = "SERVIDOR.APICE@IFPE.EDU.BR", CPF = "999.999.999-99",
                    Password = "hash", Status = "ACTIVE", Phone = "81999991234", CampiCourseId = 22
                }));
        }
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/User", update with { id = apexId, email = "SERVIDOR.APICE@IFPE.EDU.BR", name = "Servidor atualizado" })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/all?pageNumber=0&pageSize=10")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/all?pageNumber=1&pageSize=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/all?pageNumber=1&pageSize=-1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/all?pageNumber=1&pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/User/all?pageNumber=1&pageSize=999999")).StatusCode);

        var pagedUsers = await Json(await client.GetAsync("/api/User/all?pageNumber=1&pageSize=10"));
        Assert.Equal(10, pagedUsers.GetProperty("currentPageSize").GetInt32());
        Assert.True(pagedUsers.GetProperty("data").GetArrayLength() <= 10);

        var maxPagedUsers = await Json(await client.GetAsync("/api/User/all?pageNumber=1&pageSize=100"));
        Assert.Equal(100, maxPagedUsers.GetProperty("currentPageSize").GetInt32());

        await using (var db = database.Context())
        {
            var createAudit = await db.AuditEvents.SingleAsync(item => item.Action == "USER_CREATE" && item.TargetId == id.ToString() && item.Result == "SUCCESS");
            Assert.Equal(adminId.ToString(), createAudit.ActorId);
            Assert.Equal("SUCCESS", createAudit.Result);
            Assert.False(string.IsNullOrWhiteSpace(createAudit.CorrelationId));
            Assert.NotEqual(default, createAudit.OccurredAt);
            Assert.DoesNotContain(user.email, createAudit.PreviousStateJson ?? "");
            Assert.DoesNotContain(user.cpf, createAudit.NewStateJson ?? "");
            Assert.Contains("STUDENT", createAudit.NewStateJson);

            var duplicateCreateAudit = await db.AuditEvents.SingleAsync(item => item.Action == "USER_CREATE" && item.TargetId == id.ToString() && item.Result == "FAILURE");
            Assert.Equal(adminId.ToString(), duplicateCreateAudit.ActorId);

            var updateAudit = await db.AuditEvents.SingleAsync(item => item.Action == "USER_UPDATE" && item.TargetId == id.ToString() && item.Result == "SUCCESS");
            Assert.Equal("SUCCESS", updateAudit.Result);
            Assert.Contains("STUDENT", updateAudit.PreviousStateJson ?? "");
            Assert.Contains("ACTIVE", updateAudit.NewStateJson ?? "");
        }

        var auditResponse = await Json(await client.GetAsync("/api/Audit?pageNumber=1&pageSize=10"));
        Assert.Contains(auditResponse.EnumerateArray(), item => item.GetProperty("targetId").GetString() == id.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/Audit?pageSize=101")).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task UserManagementRejectsPrivilegeEscalationAndOutOfScopeChangesWithoutMutation()
    {
        long coordinatorId;
        long coordinatorCampiCourseId;
        long coordinatorCampusId;
        long coordinatorCourseId;
        long otherCampiId;
        long otherCourseId;
        string studentStatus;

        await using (var db = database.Context())
        {
            var student = await db.Users.SingleAsync(user => user.Id == studentId);
            coordinatorCampiCourseId = student.CampiCourseId!.Value;
            studentStatus = student.Status;
            var coordinatorScope = await db.CampiCourses.SingleAsync(scope => scope.Id == coordinatorCampiCourseId);
            coordinatorCampusId = coordinatorScope.CampiId;
            coordinatorCourseId = coordinatorScope.CourseId;
            var coordinatorProfile = await db.Profiles.SingleAsync(profile => profile.Role == "COORDINATOR");
            var coordinator = new gestaotcc.Domain.Entities.User.UserEntity
            {
                Name = "Coordenador sintetico",
                Email = "coordenador.seguranca@campus.ifpe.edu.br",
                Status = "ACTIVE",
                Password = "test-hash",
                CampiCourseId = coordinatorCampiCourseId,
                Profile = [coordinatorProfile]
            };
            db.Users.Add(coordinator);
            var otherScope = await db.CampiCourses.FirstAsync(scope => scope.Id != coordinatorCampiCourseId);
            otherCampiId = otherScope.CampiId;
            otherCourseId = otherScope.CourseId;
            await db.SaveChangesAsync();
            coordinatorId = coordinator.Id;
        }

        var elevatedCreate = new
        {
            name = "Tentativa de administrador",
            email = "admin.tentativa@campus.ifpe.edu.br",
            registration = "2026999",
            cpf = "123.456.789-09",
            siape = "12345",
            profile = new[] { "ADMIN" },
            phone = "81999991234",
            userClass = "2026",
            shift = 1,
            titration = "Mestrado",
            courseId = coordinatorCourseId,
            campusId = coordinatorCampusId
        };

        await Authenticate(coordinatorId);
        var elevatedCreateResponse = await client.PostAsJsonAsync("/api/User", elevatedCreate);
        Assert.True(elevatedCreateResponse.StatusCode == HttpStatusCode.Forbidden,
            $"Expected 403 Forbidden, received {(int)elevatedCreateResponse.StatusCode}: {await elevatedCreateResponse.Content.ReadAsStringAsync()}");

        await using (var db = database.Context())
        {
            Assert.False(await db.Users.AnyAsync(user => user.Email == elevatedCreate.email));
        }

        var updateOutsideScope = new
        {
            id = studentId,
            name = "Aluno sintetico",
            email = "aluna@discente.ifpe.edu.br",
            registration = "2026001",
            cpf = "123.456.789-09",
            siape = "",
            phone = "81999991234",
            userClass = "2026",
            shift = 1,
            titration = "Graduacao",
            profile = new[] { "STUDENT" },
            status = studentStatus,
            campiId = otherCampiId,
            courseId = otherCourseId
        };
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync("/api/User", updateOutsideScope)).StatusCode);

        await using (var db = database.Context())
        {
            var unchangedStudent = await db.Users.Include(user => user.Profile).SingleAsync(user => user.Id == studentId);
            Assert.Equal(coordinatorCampiCourseId, unchangedStudent.CampiCourseId);
            Assert.Equal(studentStatus, unchangedStudent.Status);
            Assert.DoesNotContain(unchangedStudent.Profile, profile => profile.Role == "ADMIN");
            var deniedEvents = await db.AuditEvents.Where(item => item.Result == "DENIED").ToListAsync();
            Assert.NotEmpty(deniedEvents);
            Assert.All(deniedEvents, item => Assert.False(string.IsNullOrWhiteSpace(item.CorrelationId)));
            Assert.Contains(deniedEvents, item => item.ActorId == coordinatorId.ToString() && item.Action == "USER_CREATE");
            Assert.Contains(deniedEvents, item => item.ActorId == coordinatorId.ToString() && item.Action == "USER_UPDATE");
        }
        await Authenticate(coordinatorId);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/Audit")).StatusCode);

        var statusChange = updateOutsideScope with
        {
            campiId = coordinatorCampusId,
            courseId = coordinatorCourseId,
            status = studentStatus == "ACTIVE" ? "INACTIVE" : "ACTIVE"
        };
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync("/api/User", statusChange)).StatusCode);

        var selfElevation = new
        {
            id = coordinatorId,
            name = "Coordenador sintetico",
            email = "coordenador.seguranca@campus.ifpe.edu.br",
            registration = "",
            cpf = "123.456.789-09",
            siape = "12345",
            phone = "81999991234",
            userClass = "",
            shift = 1,
            titration = "",
            profile = new[] { "ADMIN" },
            status = "ACTIVE",
            campiId = coordinatorCampusId,
            courseId = coordinatorCourseId
        };
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync("/api/User", selfElevation)).StatusCode);
        await using (var db = database.Context())
        {
            var unchangedCoordinator = await db.Users.Include(user => user.Profile).SingleAsync(user => user.Id == coordinatorId);
            Assert.Contains(unchangedCoordinator.Profile, profile => profile.Role == "COORDINATOR");
            Assert.DoesNotContain(unchangedCoordinator.Profile, profile => profile.Role == "ADMIN");
        }

        await Authenticate(adminId);
        var adminElevatedCreateResponse = await client.PostAsJsonAsync("/api/User", elevatedCreate);
        Assert.True(adminElevatedCreateResponse.StatusCode == HttpStatusCode.Forbidden,
            $"Expected 403 Forbidden, received {(int)adminElevatedCreateResponse.StatusCode}: {await adminElevatedCreateResponse.Content.ReadAsStringAsync()}");
        var adminPromotion = updateOutsideScope with { profile = new[] { "ADMIN" } };
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync("/api/User", adminPromotion)).StatusCode);
        await using (var db = database.Context())
        {
            Assert.False(await db.Users.AnyAsync(user => user.Email == elevatedCreate.email));
            var unchangedStudent = await db.Users.Include(user => user.Profile).SingleAsync(user => user.Id == studentId);
            Assert.DoesNotContain(unchangedStudent.Profile, profile => profile.Role == "ADMIN");
        }
    }

    [ProposalPostgresFact]
    public async Task RegistrationRequiresVerifiedInvitationAndLoginRejectsInvalidCredentials()
    {
        const string email = "novocadastro@discente.ifpe.edu.br";
        var registration = new { name = "Novo estudante", email, registration = "2026002", cpf = "123.456.789-09",
            phone = "81999991234", userClass = "2026", shift = 1, courseId = 22, campiId = 11, password = "Synthetic!234" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/User/autoregister", registration with { name = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/User/autoregister", registration)).StatusCode);
        await using (var db = database.Context())
        {
            Assert.False(await db.Users.AnyAsync(u => u.Email == email));
            db.TccInvites.Add(new() { Email = email, Code = "ABC234", IsValidCode = true, ExpirationDate = DateTime.UtcNow.AddMinutes(5), CampiId = 11, CourseId = 22 });
            await db.SaveChangesAsync();
        }
        using var verified = await client.PostAsJsonAsync("/api/Tcc/code/verify", new { userEmail = email, code = "ABC234" });
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var proof = Assert.Single(verified.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", proof, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", proof, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/User/autoregister", registration)).StatusCode);
        async Task<HttpResponseMessage> RegisterWithProof(string cookie)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/User/autoregister") { Content = JsonContent.Create(registration) };
            request.Headers.Add("Cookie", cookie);
            return await client.SendAsync(request);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await RegisterWithProof($"{RegistrationProof.CookieName}=invalid")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RegisterWithProof(proof.Split(';')[0])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RegisterWithProof(proof.Split(';')[0])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Auth/login", new { email = "invalid", password = "" })).StatusCode);
        var login = await Json(await client.PostAsJsonAsync("/api/Auth/login", new { email, password = registration.password }));
        Assert.False(string.IsNullOrWhiteSpace(login.GetProperty("accessToken").GetString()));
        Assert.False(login.GetProperty("isTempDevTestPassword").GetBoolean());
        await using (var db = database.Context())
        {
            var registeredUser = await db.Users.SingleAsync(u => u.Email == email);
            registeredUser.Password = "legacy-plaintext";
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/Auth/login", new { email, password = "legacy-plaintext" })).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task BankingLoginRejectsMissingAndUnknownTokens()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Auth/banking-login", new { token = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/Auth/banking-login", new { token = "invalid-token" })).StatusCode);
    }

    [ProposalPostgresFact]
    public async Task PublicAuthenticationAlsoLimitsTheSameAccountAcrossTrustedClientAddresses()
    {
        async Task<HttpStatusCode> Login(string email, string address, bool browser = false)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, browser ? "/api/Auth/session/login" : "/api/Auth/login")
            {
                Content = JsonContent.Create(new { email, password = "Synthetic!234" })
            };
            request.Headers.Add("X-Forwarded-For", address);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        for (var index = 0; index < 10; index++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, await Login(index % 2 == 0 ? "FIRST@ifpe.edu.br" : "first@ifpe.edu.br",
                index % 2 == 0 ? "192.0.2.10" : "192.0.2.11", browser: index % 2 == 0));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Login("first@ifpe.edu.br", "192.0.2.10", browser: true));
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await Login("another@ifpe.edu.br", "192.0.2.10"));
    }

    [ProposalPostgresFact]
    public async Task OpenApiIncludesAdministrativeAndProposalRoutesAndBearerAuthentication()
    {
        _ = app.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>()
            .GetSwagger("v1");
        var document = await Json(await client.GetAsync("/swagger/v1/swagger.json"));
        Assert.True(document.GetProperty("paths").TryGetProperty("/api/Tcc/proposal", out _));
        Assert.True(document.GetProperty("paths").TryGetProperty("/api/User", out _));
        Assert.Equal("Authorization", document.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("Bearer").GetProperty("name").GetString());
        Assert.Contains("object-src 'none'", (await client.GetAsync("/swagger/v1/swagger.json")).Headers.GetValues("Content-Security-Policy").Single());
    }

    [ProposalPostgresFact]
    public async Task MissingTccResourcesReturnDocumentedFailuresWithoutWritingData()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Tcc/999999/schedule/calendar.ics")).StatusCode);
        // Perfis sintéticos para exercitar os adaptadores HTTP; o JWT ainda é validado contra o banco.
        await using (var db = database.Context())
        {
            var admin = await db.Users.Include(u => u.Profile).SingleAsync(u => u.Id == adminId);
            admin.Profile = await db.Profiles.ToListAsync(); await db.SaveChangesAsync();
        }
        await Authenticate(adminId);
        async Task Check(HttpMethod method, string path, object? body, HttpStatusCode expected)
        {
            using var request = new HttpRequestMessage(method, path);
            if (body != null) request.Content = JsonContent.Create(body);
            using var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == expected, $"{method} {path}: esperado {(int)expected}; recebido {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
        var reason = new { reason = "Justificativa sintética com mais de vinte caracteres." };
        await Check(HttpMethod.Get, "/api/Tcc?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/cancellation?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/advisor-change?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/999999/schedule/calendar.ics", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/cancellation/approve?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/cancellation/request", new { reason.reason, idTcc = 999999 }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/999999/conclude-presentation", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/schedule/email?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/approve-proposal", new { }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/reject-proposal", reason, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/reformulate-proposal", new { title = "Proposta sintética", summary = "Resumo sintético" }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/cancel-proposal", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/confirm-hardcover", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/forward-library", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/confirm-library", new { }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/999999/final-file/download", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/999999/request-advisor-departure", new { reason.reason, suggestedAdvisorId = studentId }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Post, "/api/Tcc/advisor-change/request", new { tccId = 999999, reason.reason, requesterRole = "ADVISOR", suggestedAdvisorId = studentId }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/advisor-change/approve", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Patch, "/api/Tcc/999999/advisor-change/reject", new { reviewNotes = reason.reason }, HttpStatusCode.NotFound);
        var schedule = new gestaotcc.Domain.Dtos.Tcc.ScheduleTccDTO(DateOnly.FromDateTime(DateTime.Today.AddDays(10)), new TimeOnly(10, 0), "Sala de teste", 999999,
            [new("Docente interno", "internal@example.com", "BANKING", studentId), new("Docente externo", "external@example.com", "BANKING")]);
        await Check(HttpMethod.Post, "/api/Tcc/schedule", schedule, HttpStatusCode.NotFound);
        await Check(HttpMethod.Put, "/api/Tcc/schedule", schedule, HttpStatusCode.NotFound);
        await Check(HttpMethod.Put, "/api/Tcc/999999", new { title = "Título revisado", summary = "Resumo válido" }, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/workflow?tccId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Signature/document?tccId=999999&documentId=999999&studentId=0", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Signature/document/download?tccId=999999&documentId=999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Signature/all/documents/download/999999", null, HttpStatusCode.NotFound);
        await Check(HttpMethod.Get, "/api/Tcc/library-pending", null, HttpStatusCode.OK);
        await Check(HttpMethod.Get, "/api/Tcc/coordination-pending", null, HttpStatusCode.OK);
        await Check(HttpMethod.Get, "/api/Tcc/banking/pending-evaluations", null, HttpStatusCode.OK);
        await using var verify = database.Context();
        Assert.Empty(await verify.Tccs.ToListAsync());
        Assert.Empty(await verify.Documents.ToListAsync());
    }
}
