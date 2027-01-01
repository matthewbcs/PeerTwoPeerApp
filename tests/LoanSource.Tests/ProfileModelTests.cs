using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace LoanSource.Tests;

/// <summary>Checks how the profiles are mapped to tables. None of these tests need a SQL Server.</summary>
public sealed class ProfileModelTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=db.invalid").Options);

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData(typeof(BorrowerProfile), "BorrowerProfiles")]
    [InlineData(typeof(InvestorProfile), "InvestorProfiles")]
    public void Table_HasOnlyTheExpectedColumns(Type profile, string table)
    {
        var entity = EntityFor(profile);

        Assert.Equal(table, entity.GetTableName());
        Assert.Equal(
            ["CreatedAtUtc datetime2(3)", "FirstName nvarchar(100) null", "LastName nvarchar(100) null",
                "UpdatedAtUtc datetime2(3) null", "UserId nvarchar(450)"],
            entity.GetProperties()
                .Select(column => $"{column.Name} {column.GetColumnType()}{(column.IsNullable ? " null" : "")}")
                .Order());
        Assert.Equal("SYSUTCDATETIME()", entity.FindProperty("CreatedAtUtc")!.GetDefaultValueSql());
    }

    [Theory]
    [InlineData(typeof(BorrowerProfile))]
    [InlineData(typeof(InvestorProfile))]
    public void Profile_BelongsToExactlyOneUser(Type profile)
    {
        var entity = EntityFor(profile);

        // A user cannot have two profiles of the same type, because the user's ID is the whole primary key.
        Assert.Equal("UserId", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);

        var relationship = Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(ApplicationUser), relationship.PrincipalEntityType.ClrType);
        Assert.Equal("UserId", Assert.Single(relationship.Properties).Name);
        Assert.True(relationship.IsUnique);
        Assert.True(relationship.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, relationship.DeleteBehavior);
    }

    // The design-time model keeps details that the running application drops, such as column defaults.
    private IEntityType EntityFor(Type type) =>
        _context.GetService<IDesignTimeModel>().Model.FindEntityType(type)!;
}
