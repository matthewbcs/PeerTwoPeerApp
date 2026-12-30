using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LoanSource.Infrastructure.Persistence;

/// <summary>
/// The application's only database context. The base class adds the Identity tables, such as AspNetUsers.
/// Other entities are added with the features that need them, each with its mapping in Configurations.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<BorrowerProfile> BorrowerProfiles => Set<BorrowerProfile>();

    public DbSet<InvestorProfile> InvestorProfiles => Set<InvestorProfile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // The base class maps the Identity tables, so it has to run first.
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
