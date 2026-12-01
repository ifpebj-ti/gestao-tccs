using gestaotcc.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace gestaotcc.Infra.Database.PostgresSql.Configuration;

public class AuditEventConfiguration : IEntityTypeConfiguration<AuditEventEntity>
{
    public void Configure(EntityTypeBuilder<AuditEventEntity> builder)
    {
        builder.ToTable("audit_events");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ActorId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.TargetId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Result).HasMaxLength(30).IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.PreviousStateJson).HasColumnType("jsonb");
        builder.Property(x => x.NewStateJson).HasColumnType("jsonb");
        builder.HasIndex(x => x.OccurredAt);
        builder.HasIndex(x => new { x.ActorId, x.OccurredAt });
    }
}
