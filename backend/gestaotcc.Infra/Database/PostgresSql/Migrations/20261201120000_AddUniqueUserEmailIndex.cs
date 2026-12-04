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
