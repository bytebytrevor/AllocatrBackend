using AllocatrApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AllocatrApi.Data.Configurations;

public sealed class AccountSettingsConfiguration : IEntityTypeConfiguration<AllocatrUser>
{
    public void Configure(EntityTypeBuilder<AllocatrUser> builder)
    {
        builder.Property(u => u.EmailProjectInvitations).HasDefaultValue(true);
        builder.Property(u => u.EmailInvitationResponses).HasDefaultValue(true);
        builder.Property(u => u.EmailProjectChanges).HasDefaultValue(true);
    }
}
