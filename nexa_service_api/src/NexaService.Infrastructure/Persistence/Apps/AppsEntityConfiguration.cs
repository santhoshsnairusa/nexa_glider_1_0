using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class AppsEntityConfiguration : IEntityTypeConfiguration<AppApplication>
{
    public void Configure(EntityTypeBuilder<AppApplication> builder)
    {
        builder.Property(e => e.Status).HasDefaultValue("DRAFT");
        builder.Property(e => e.PublicationStatus).HasDefaultValue("DRAFT");
        builder.Property(e => e.AllowSelfSubscribe).HasDefaultValue(true);
    }
}
