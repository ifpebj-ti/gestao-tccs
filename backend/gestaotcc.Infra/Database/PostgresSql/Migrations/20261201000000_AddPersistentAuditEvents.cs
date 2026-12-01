using gestaotcc.Infra.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace gestaotcc.Infra.Database.PostgresSql.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261201000000_AddPersistentAuditEvents")]
public partial class AddPersistentAuditEvents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "audit_events",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ActorId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                TargetId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Result = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CorrelationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PreviousStateJson = table.Column<string>(type: "jsonb", nullable: true),
                NewStateJson = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_audit_events", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_audit_events_ActorId_OccurredAt", table: "audit_events", columns: new[] { "ActorId", "OccurredAt" });
        migrationBuilder.CreateIndex(name: "IX_audit_events_OccurredAt", table: "audit_events", column: "OccurredAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "audit_events");
}
