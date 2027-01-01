using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoanSource.Infrastructure.Persistence.Configurations;

internal sealed class InvestorProfileConfiguration : IEntityTypeConfiguration<InvestorProfile>
{
    public void Configure(EntityTypeBuilder<InvestorProfile> builder)
    {
        // The user's ID is the primary key, so the database refuses a second investor profile for a user.
        builder.HasKey(profile => profile.UserId);

        // Restrict stops an account from being deleted while it still has a profile.
        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<InvestorProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(profile => profile.FirstName).HasMaxLength(PersonName.MaxLength);
        builder.Property(profile => profile.LastName).HasMaxLength(PersonName.MaxLength);
        builder.Property(profile => profile.CreatedAtUtc).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(profile => profile.UpdatedAtUtc).HasPrecision(3);
    }
}
