using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace gestaotcc.Infra.Database.PostgresSql.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261201130000_AddUniqueSignatureDocumentUserIndex")]
public partial class AddUniqueSignatureDocumentUserIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Signatures_DocumentId",
            table: "Signatures");

        migrationBuilder.CreateIndex(
            name: "IX_Signatures_DocumentId_UserId",
            table: "Signatures",
            columns: new[] { "DocumentId", "UserId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Signatures_DocumentId_UserId",
            table: "Signatures");

        migrationBuilder.CreateIndex(
            name: "IX_Signatures_DocumentId",
            table: "Signatures",
            column: "DocumentId");
    }
}
