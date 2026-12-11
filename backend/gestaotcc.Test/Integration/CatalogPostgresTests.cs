using gestaotcc.Infra.Database;
using gestaotcc.Infra.Database.PostgresSql;
using gestaotcc.Infra.Gateways;
using gestaotcc.Domain.Entities.Campi;
using gestaotcc.Domain.Entities.Course;
using gestaotcc.Domain.Entities.Document;
using gestaotcc.Domain.Entities.Semester;
using gestaotcc.Domain.Entities.Signature;
using gestaotcc.Domain.Entities.Tcc;
using gestaotcc.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace gestaotcc.Test.Integration;

// Executa apenas no PostgreSQL descartável, em um schema exclusivo por teste.
public class CatalogPostgresTests : IAsyncLifetime
{
    private readonly string schema = "catalog_test_" + Guid.NewGuid().ToString("N");
    private string connectionString = "";

    internal AppDbContext Context() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, options =>
                options.MigrationsHistoryTable("__EFMigrationsHistory", schema))
            .Options);

    public async Task InitializeAsync()
    {
        var raw = Environment.GetEnvironmentVariable("GRADUS_PROPOSAL_TEST_DATABASE");
        if (raw == null) return;

        var settings = new NpgsqlConnectionStringBuilder(raw);
        if (settings.Database != "gradus_proposal_test" ||
            settings.Host != "127.0.0.1" ||
            settings.Port != 55439)
        {
            throw new InvalidOperationException(
                "Use somente o PostgreSQL temporário de testes.");
        }

        settings.SearchPath = schema;
        connectionString = settings.ConnectionString;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command =
            new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection);
        await command.ExecuteNonQueryAsync();

        await using var db = Context();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (connectionString == "") return;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command =
            new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", connection);
        await command.ExecuteNonQueryAsync();
        NpgsqlConnection.ClearPool(connection);
    }

    [ProposalPostgresFact]
    public async Task InitializationIsIdempotentAndPreservesExistingAccounts()
    {
        await using var db = Context();
        var bcrypt = new BcryptGateway();

        DbInitializer.Initialize(db, bcrypt, seedDevelopmentUsers: true);
        var original = await db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        var documents = await db.DocumentTypes.CountAsync();

        Assert.Equal(7, await db.Profiles.CountAsync());
        Assert.Equal(11, await db.Campi.CountAsync());
        Assert.Equal(22, await db.Courses.CountAsync());
        Assert.Equal(2, original.Count);
        Assert.All(original, user => Assert.NotEqual("Senha@123", user.Password));

        var admin = await db.Users
            .Include(u => u.Profile)
            .SingleAsync(u => u.Email == "dev-test@ifpe.edu.br");

        Assert.Contains(admin.Profile, profile => profile.Role == "ADMIN");

        admin.Name = "Nome alterado pelo usuário";
        await db.SaveChangesAsync();

        DbInitializer.Initialize(db, bcrypt, seedDevelopmentUsers: true);
        db.ChangeTracker.Clear();

        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Equal(documents, await db.DocumentTypes.CountAsync());
        Assert.Equal(
            "Nome alterado pelo usuário",
            (await db.Users.SingleAsync(u => u.Id == admin.Id)).Name);
        Assert.Equal(
            original.Select(user => user.Password),
            await db.Users.OrderBy(user => user.Id)
                .Select(user => user.Password)
                .ToListAsync());

        // Sequences continuam válidas após os IDs explícitos da carga inicial.
        var campus = new CampiEntity
        {
            Name = "Campus adicional",
            City = "Teste"
        };

        db.Campi.Add(campus);
        await db.SaveChangesAsync();

        Assert.True(campus.Id > 11);
    }

    [ProposalPostgresFact]
    public async Task DevelopmentSeedUsesLocalPasswordAndCreatesDistinctK6Accounts()
    {
        await using var db = Context();
        var bcrypt = new BcryptGateway();
        var localSeedPassword = Guid.NewGuid().ToString("N") + "aA1!";

        DbInitializer.Initialize(
            db,
            bcrypt,
            seedDevelopmentUsers: true,
            additionalDevelopmentAdminUsers: 3,
            developmentSeedPassword: localSeedPassword);

        var users = await db.Users.AsNoTracking().ToListAsync();
        Assert.Equal(5, users.Count);
        Assert.All(users, user => Assert.True(bcrypt.VerifyHashPassword(user, localSeedPassword)));
        Assert.Equal(
            new[] { "dev-k6-01@ifpe.edu.br", "dev-k6-02@ifpe.edu.br", "dev-k6-03@ifpe.edu.br" },
            users.Where(user => user.Email.StartsWith("dev-k6-", StringComparison.Ordinal))
                .Select(user => user.Email)
                .OrderBy(email => email)
                .ToArray());
    }

    [ProposalPostgresFact]
    public async Task CourseAndCampusCrudPersistsLinksAndUpdatesWithoutChangingOtherCampuses()
    {
        await using var db = Context();
        var gateway = new CourseGateway(db);

        var campus = await gateway.InsertCampi(
            new CampiEntity { Name = "Campus A", City = "Cidade A" });
        var other = await gateway.InsertCampi(
            new CampiEntity { Name = "Campus B", City = "Cidade B" });
        var course = await gateway.InsertCourse(
            new CourseEntity { Name = "Curso A", Level = "Superior" },
            campus.Id);

        var linked = await gateway.FindByCampiAndCourseId(campus.Id, course.Id);

        Assert.NotNull(linked);
        Assert.Equal(course.Id, (await gateway.FindByName("Curso A")).Id);
        Assert.Equal(
            course.Id,
            (await gateway.FindAllCoursesByCampiCourseId(linked.Id)).Single().Id);
        Assert.Empty(
            (await gateway.FindAllCampis())
                .Single(item => item.Id == other.Id)
                .CampiCourses);

        campus.City = "Cidade atualizada";
        await gateway.UpdateCampi(campus);

        course.Level = "Tecnólogo";
        await gateway.UpdateCourse(course);

        Assert.Equal("Cidade atualizada", (await gateway.FindCampiById(campus.Id)).City);
        Assert.Equal("Tecnólogo", (await gateway.FindCourseById(course.Id)).Level);

        await gateway.DeleteCourse(course.Id);
        await gateway.DeleteCampi(campus.Id);

        Assert.Equal(other.Id, (await gateway.FindAllCampis()).Single().Id);
        await Assert.ThrowsAsync<Exception>(() => gateway.FindCourseById(course.Id));
        await Assert.ThrowsAsync<Exception>(() => gateway.FindCampiById(campus.Id));
        await Assert.ThrowsAsync<Exception>(() => gateway.FindByName("Curso inexistente"));
    }

    [ProposalPostgresFact]
    public async Task SemestersPersistActivityOrderingAndDeletion()
    {
        await using var db = Context();
        var gateway = new SemesterGateway(db);

        var previous = await gateway.Insert(new SemesterEntity
        {
            Name = "2026.1",
            IsActive = false,
            StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 6, 30, 0, 0, 0, DateTimeKind.Utc)
        });

        var current = await gateway.Insert(new SemesterEntity
        {
            Name = "2026.2",
            IsActive = true,
            StartDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        });

        Assert.Equal(
            new[] { current.Id, previous.Id },
            (await gateway.FindAll()).Select(semester => semester.Id));
        Assert.Equal(current.Id, (await gateway.FindActive()).Single().Id);

        current.IsActive = false;
        await gateway.Update(current);

        Assert.Empty(await gateway.FindActive());
        Assert.False((await gateway.FindById(current.Id))!.IsActive);

        await gateway.Delete(previous.Id);
        await gateway.Delete(previous.Id);

        Assert.Null(await gateway.FindById(previous.Id));
        Assert.Single(await gateway.FindAll());
    }

    [ProposalPostgresFact]
    public async Task EmptyDatabaseMigrationRoundTripRecreatesAUsableCatalog()
    {
        // Valida a reversibilidade do esquema vazio; nunca aplica downgrade a dados da aplicação.
        await using var db = Context();

        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.NotEmpty(migrations);

        await db.GetService<IMigrator>().MigrateAsync("0");
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());

        await db.Database.MigrateAsync();

        Assert.Equal(migrations, (await db.Database.GetAppliedMigrationsAsync()).ToArray());

        DbInitializer.Initialize(db, new BcryptGateway(), seedDevelopmentUsers: true);

        Assert.Equal(22, await db.Courses.CountAsync());
        Assert.Equal(7, await db.Profiles.CountAsync());
        Assert.Equal(2, await db.Users.CountAsync());
        Assert.NotEmpty(await db.DocumentTypes.ToListAsync());
    }

    [ProposalPostgresFact]
    public async Task SignaturesEnforceUniqueConstraintOnDocumentAndUser()
    {
        await using var db = Context();
        DbInitializer.Initialize(db, new BcryptGateway(), seedDevelopmentUsers: true);

        var user = await db.Users.FirstAsync();
        var docType = await db.DocumentTypes.FirstAsync();

        var semester = new SemesterEntity
        {
            Name = "2026.2",
            IsActive = true,
            StartDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        };

        db.Semesters.Add(semester);
        await db.SaveChangesAsync();

        var doc = new DocumentEntity
        {
            DocumentTypeId = docType.Id,
            FileName = "doc-unique-test"
        };

        var tcc = new TccEntity
        {
            Title = "TCC Assinatura Única",
            Step = "START_AND_ORGANIZATION",
            Status = "IN_PROGRESS",
            CreationDate = DateTime.UtcNow,
            SemesterId = semester.Id,
            Documents = new List<DocumentEntity> { doc }
        };

        db.Tccs.Add(tcc);
        await db.SaveChangesAsync();

        db.Signatures.Add(new SignatureEntity
        {
            DocumentId = doc.Id,
            UserId = user.Id,
            SignatureDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var gateway = new TccGateway(db);
        doc.Signatures.Add(new SignatureEntity
        {
            DocumentId = doc.Id,
            UserId = user.Id,
            SignatureDate = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DuplicateSignatureException>(() => gateway.Update(tcc));
    }

    [ProposalPostgresFact]
    public async Task DependentChecksDetectLinkedCoursesUsersAndTccs()
    {
        await using var db = Context();
        DbInitializer.Initialize(db, new BcryptGateway(), seedDevelopmentUsers: true);

        var courseGateway = new CourseGateway(db);
        var semesterGateway = new SemesterGateway(db);

        var userWithCourse = await db.Users
            .Include(user => user.CampiCourse)
            .FirstAsync(user => user.CampiCourse != null);

        Assert.True(await courseGateway.HasCampiDependents(userWithCourse.CampiCourse!.CampiId));
        Assert.True(await courseGateway.HasCourseDependents(userWithCourse.CampiCourse!.CourseId));

        var semester = await semesterGateway.Insert(new SemesterEntity
        {
            Name = "2026.2",
            IsActive = true,
            StartDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        });

        Assert.False(await semesterGateway.HasDependents(semester.Id));

        db.Tccs.Add(new TccEntity
        {
            Title = "TCC Dependente",
            Step = "START_AND_ORGANIZATION",
            Status = "IN_PROGRESS",
            CreationDate = DateTime.UtcNow,
            SemesterId = semester.Id
        });
        await db.SaveChangesAsync();

        Assert.True(await semesterGateway.HasDependents(semester.Id));
    }

    [ProposalPostgresFact]
    public async Task DatabaseConstraintsPreventDeletingCatalogRowsWithDependents()
    {
        await using var db = Context();
        DbInitializer.Initialize(db, new BcryptGateway(), seedDevelopmentUsers: true);

        var user = await db.Users
            .Include(item => item.CampiCourse)
            .FirstAsync(item => item.CampiCourse != null);
        var link = user.CampiCourse!;

        var semester = await new SemesterGateway(db).Insert(new SemesterEntity
        {
            Name = "2027.1",
            IsActive = true,
            StartDate = new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 7, 31, 0, 0, 0, DateTimeKind.Utc)
        });

        var tcc = new TccEntity
        {
            Title = "TCC com semestre protegido",
            Step = "START_AND_ORGANIZATION",
            Status = "IN_PROGRESS",
            CreationDate = DateTime.UtcNow,
            SemesterId = semester.Id
        };

        db.Tccs.Add(tcc);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<PostgresException>(() => db.Campi
            .Where(campus => campus.Id == link.CampiId)
            .ExecuteDeleteAsync());
        await Assert.ThrowsAsync<PostgresException>(() => db.Courses
            .Where(course => course.Id == link.CourseId)
            .ExecuteDeleteAsync());
        await Assert.ThrowsAsync<PostgresException>(() => db.CampiCourses
            .Where(item => item.Id == link.Id)
            .ExecuteDeleteAsync());
        await Assert.ThrowsAsync<PostgresException>(() => db.Semesters
            .Where(item => item.Id == semester.Id)
            .ExecuteDeleteAsync());

        db.ChangeTracker.Clear();

        Assert.Equal(
            (long?)link.Id,
            await db.Users.Where(item => item.Id == user.Id)
                .Select(item => item.CampiCourseId)
                .SingleAsync());
        Assert.Equal(
            (long?)semester.Id,
            await db.Tccs.Where(item => item.Id == tcc.Id)
                .Select(item => item.SemesterId)
                .SingleAsync());

        await ConcurrentCampusDeletionAndCourseCreationKeepCatalogConsistent();
        await ConcurrentSemesterDeletionAndTccCreationNeverClearOrLeaveBrokenLinks();
    }

    private async Task ConcurrentCampusDeletionAndCourseCreationKeepCatalogConsistent()
    {
        await using var setup = Context();
        var initialGateway = new CourseGateway(setup);

        var campus = await initialGateway.InsertCampi(new CampiEntity
        {
            Name = "Campus concorrente " + Guid.NewGuid().ToString("N"),
            City = "Teste"
        });

        async Task<gestaotcc.Domain.Errors.ResultPattern<CourseEntity>> CreateCourse()
        {
            await using var db = Context();
            var gateway = new CourseGateway(db);

            return await gateway.AtomicCatalogWrite(async () =>
            {
                if (await gateway.FindCampiForUpdate(campus.Id) is null)
                {
                    return gestaotcc.Domain.Errors.ResultPattern<CourseEntity>
                        .FailureResult("Campus removido", 404);
                }

                var course = await gateway.InsertCourse(
                    new CourseEntity(
                        0,
                        "Curso concorrente " + Guid.NewGuid().ToString("N"),
                        "Superior"),
                    campus.Id);

                return gestaotcc.Domain.Errors.ResultPattern<CourseEntity>
                    .SuccessResult(course);
            });
        }

        async Task<gestaotcc.Domain.Errors.ResultPattern<bool>> DeleteCampus()
        {
            await using var db = Context();
            var gateway = new CourseGateway(db);

            return await gateway.AtomicCatalogWrite(async () =>
            {
                if (await gateway.FindCampiForUpdate(campus.Id) is null)
                {
                    return gestaotcc.Domain.Errors.ResultPattern<bool>
                        .FailureResult("Campus removido", 404);
                }

                if (await gateway.HasCampiDependents(campus.Id))
                {
                    return gestaotcc.Domain.Errors.ResultPattern<bool>
                        .FailureResult("Campus vinculado", 409);
                }

                await gateway.DeleteCampi(campus.Id);

                return gestaotcc.Domain.Errors.ResultPattern<bool>
                    .SuccessResult(true);
            });
        }

        var createTask = CreateCourse();
        var deleteTask = DeleteCampus();

        await Task.WhenAll(createTask, deleteTask);

        var createResult = await createTask;
        var deleteResult = await deleteTask;

        Assert.True(
            createResult.IsSuccess &&
            !deleteResult.IsSuccess &&
            deleteResult.ErrorDetails?.Status == 409 ||
            !createResult.IsSuccess &&
            createResult.ErrorDetails?.Status == 404 &&
            deleteResult.IsSuccess);

        Assert.Equal(
            createResult.IsSuccess,
            await setup.Campi.AnyAsync(item => item.Id == campus.Id));
        Assert.Equal(
            createResult.IsSuccess,
            await setup.CampiCourses.AnyAsync(item => item.CampiId == campus.Id));
    }

    private async Task ConcurrentSemesterDeletionAndTccCreationNeverClearOrLeaveBrokenLinks()
    {
        await using var setup = Context();

        var semester = await new SemesterGateway(setup).Insert(new SemesterEntity
        {
            Name = "Sem-" + Guid.NewGuid().ToString("N"),
            IsActive = true,
            StartDate = new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2027, 7, 31, 0, 0, 0, DateTimeKind.Utc)
        });

        async Task<Exception?> CreateTcc()
        {
            await using var db = Context();
            db.Tccs.Add(new TccEntity
            {
                Title = "TCC concorrente " + Guid.NewGuid().ToString("N"),
                Step = "START_AND_ORGANIZATION",
                Status = "IN_PROGRESS",
                CreationDate = DateTime.UtcNow,
                SemesterId = semester.Id
            });

            try
            {
                await db.SaveChangesAsync();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        async Task<Exception?> DeleteSemester()
        {
            await using var db = Context();

            try
            {
                await new SemesterGateway(db).Delete(semester.Id);
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        var createTask = CreateTcc();
        var deleteTask = DeleteSemester();

        await Task.WhenAll(createTask, deleteTask);

        var semesterExists = await setup.Semesters.AnyAsync(item => item.Id == semester.Id);
        var tccSemesterId = await setup.Tccs
            .Where(item => item.Title.StartsWith("TCC concorrente "))
            .Select(item => item.SemesterId)
            .SingleOrDefaultAsync();

        Assert.True(
            semesterExists && tccSemesterId == semester.Id ||
            !semesterExists && tccSemesterId is null);

        var createFailure = await createTask;
        var deleteFailure = await deleteTask;

        Assert.True(
            createFailure is null && deleteFailure is RecordHasDependentsException ||
            createFailure is DbUpdateException && deleteFailure is null);
    }
}
