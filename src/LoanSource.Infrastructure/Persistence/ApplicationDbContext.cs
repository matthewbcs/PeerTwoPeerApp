using Microsoft.EntityFrameworkCore;

namespace LoanSource.Infrastructure.Persistence;

/// <summary>The application's only database context. Entities are added with the features that need them.</summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options);
