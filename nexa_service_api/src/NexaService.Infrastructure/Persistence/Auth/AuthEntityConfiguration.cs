using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class AuthEntityConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(e => e.Id).HasColumnType("text");
        builder.Property(e => e.PasswordHash).HasColumnType("text");
        builder.Property(e => e.Status).HasDefaultValue("PENDING");
        builder.Property(e => e.AuthVersion).HasDefaultValue(0);
    }
}
