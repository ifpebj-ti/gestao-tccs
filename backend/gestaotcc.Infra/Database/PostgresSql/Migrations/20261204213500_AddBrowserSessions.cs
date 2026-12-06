using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace gestaotcc.Infra.Database.PostgresSql.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261204213500_AddBrowserSessions")]
public class AddBrowserSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BrowserSessions",
            columns: table => new
            {
                TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UserId = table.Column<long>(type: "bigint", nullable: false),
                AccountStamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                IdleUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_BrowserSessions", session => session.TokenHash));

        migrationBuilder.CreateIndex(name: "IX_BrowserSessions_ExpiresAt", table: "BrowserSessions", column: "ExpiresAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("BrowserSessions");
}
