using gestaotcc.Domain.Entities.User;
using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace gestaotcc.Test.Integration;

[CollectionDefinition("User email migration tests", DisableParallelization = true)]
public sealed class UserEmailMigrationTestCollection { }

[Collection("User email migration tests")]
public class UserEmailMigrationTests : IAsyncLifetime
{
    private const string LastMigrationBeforeEmailIndexes = "20261201000000_AddPersistentAuditEvents";
    private readonly string schema = "user_email_migration_" + Guid.NewGuid().ToString("N");
    private string connectionString = string.Empty;

    private AppDbContext Context() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(connectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options);

    public async Task InitializeAsync()
    {
        var raw = Environment.GetEnvironmentVariable("GRADUS_PROPOSAL_TEST_DATABASE");
        if (raw is null) return;

        var settings = new NpgsqlConnectionStringBuilder(raw);
        if (settings.Database != "gradus_proposal_test" || settings.Host != "127.0.0.1" || settings.Port != 55439)
            throw new InvalidOperationException("Use somente o PostgreSQL temporário de testes.");

        settings.SearchPath = schema;
        connectionString = settings.ConnectionString;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using (var createSchema = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection))
            await createSchema.ExecuteNonQueryAsync();

        await using var db = Context();
        await db.GetService<IMigrator>().MigrateAsync(LastMigrationBeforeEmailIndexes);
    }

    public async Task DisposeAsync()
    {
        if (connectionString.Length == 0) return;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var dropSchema = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", connection);
        await dropSchema.ExecuteNonQueryAsync();
        NpgsqlConnection.ClearPool(connection);
    }

    [ProposalPostgresFact]
    public async Task Migration_NormalizesExistingEmailBeforeCreatingUniqueIndexes()
    {
        await using var db = Context();
        db.Users.Add(NewUser(" Legacy.User@Example.org "));
        await db.SaveChangesAsync();

        await db.Database.MigrateAsync();

        Assert.Equal("legacy.user@example.org", await db.Users.Select(user => user.Email).SingleAsync());
        Assert.True(await IndexExists(db, "IX_Users_Email_Lower"));
    }

    [ProposalPostgresFact]
    public async Task Migration_AbortsWithoutChangingRowsWhenNormalizedEmailsCollide()
    {
        await using var db = Context();
        db.Users.AddRange(NewUser("Legacy.User@Example.org"), NewUser("legacy.user@example.org"));
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());

        Assert.Contains("1 duplicate groups", error.MessageText);
        Assert.DoesNotContain("Legacy.User@Example.org", error.MessageText);
        db.ChangeTracker.Clear();
        Assert.Equal(
            ["Legacy.User@Example.org", "legacy.user@example.org"],
            await db.Users.AsNoTracking().OrderBy(user => user.Id).Select(user => user.Email).ToListAsync());
        Assert.False(await IndexExists(db, "IX_Users_Email_Lower"));
        Assert.DoesNotContain("20261201120000_AddUniqueUserEmailIndex", await db.Database.GetAppliedMigrationsAsync());
    }

    [ProposalPostgresFact]
    public async Task Migration_AbortsWithoutChangingRowsWhenEmailIsBlank()
    {
        await using var db = Context();
        db.Users.Add(NewUser("   "));
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());

        Assert.Contains("0 duplicate groups and 1 blank values", error.MessageText);
        db.ChangeTracker.Clear();
        Assert.Equal("   ", await db.Users.AsNoTracking().Select(user => user.Email).SingleAsync());
        Assert.False(await IndexExists(db, "IX_Users_Email_Lower"));
    }

    private static UserEntity NewUser(string email) => new()
    {
        Name = "Legacy account",
        Email = email,
        CPF = "00000000000",
        Password = "already-hashed-test-value",
        Status = "ACTIVE",
        Phone = "0000000000"
    };

    private static async Task<bool> IndexExists(AppDbContext db, string indexName)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT to_regclass(@index_name) IS NOT NULL";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "index_name";
        parameter.Value = $"\"{indexName}\"";
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
