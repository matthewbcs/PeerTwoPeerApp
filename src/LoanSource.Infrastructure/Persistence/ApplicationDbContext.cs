using LoanSource.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LoanSource.Infrastructure.Persistence;

/// <summary>
/// The application's only database context. The base class adds the Identity tables, such as AspNetUsers.
/// Other entities are added with the features that need them.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options);
