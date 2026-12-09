using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace gestaotcc.Infra.Database.PostgresSql.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261201120000_AddUniqueUserEmailIndex")]
public partial class AddUniqueUserEmailIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE "Users" IN ACCESS EXCLUSIVE MODE;

            DO $$
            DECLARE
                duplicate_group_count BIGINT;
                blank_email_count BIGINT;
            BEGIN
                SELECT COUNT(*) INTO blank_email_count
                FROM "Users"
                WHERE "Email" IS NULL OR BTRIM("Email") = '';

                SELECT COUNT(*) INTO duplicate_group_count
                FROM (
                    SELECT LOWER(BTRIM("Email")) AS normalized_email
                    FROM "Users"
                    GROUP BY LOWER(BTRIM("Email"))
                    HAVING COUNT(*) > 1
                ) AS duplicate_emails;

                IF duplicate_group_count > 0 OR blank_email_count > 0 THEN
                    RAISE EXCEPTION 'User email migration preflight failed: % duplicate groups and % blank values. No user rows were changed. Resolve the accounts manually and retry.',
                        duplicate_group_count, blank_email_count;
                END IF;
            END;
            $$;

            UPDATE "Users"
            SET "Email" = LOWER(BTRIM("Email"))
            WHERE "Email" IS DISTINCT FROM LOWER(BTRIM("Email"));
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);

        migrationBuilder.Sql("CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Users_Email_Lower\" ON \"Users\" (LOWER(\"Email\"));");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Users_Email_Lower\";");

        migrationBuilder.DropIndex(
            name: "IX_Users_Email",
            table: "Users");
    }
}
