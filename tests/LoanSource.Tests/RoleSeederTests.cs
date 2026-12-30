using LoanSource.Application.Accounts;
using LoanSource.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>
/// Checks the role seeder with the real application's Identity setup. The roles are kept in memory, so none of
/// these tests need a SQL Server.
/// </summary>
public sealed class RoleSeederTests : IDisposable
{
    private readonly InMemoryRoleStore _store = new();
    private readonly WebApplicationFactory<Program> _factory;

    public RoleSeederTests() =>
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=Roles");
            builder.ConfigureTestServices(services => services.AddSingleton<IRoleStore<IdentityRole>>(_store));
        });

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task RunningTwice_LeavesOneOfEachRole()
    {
        await SeedAsync();
        var ids = _store.Roles.Select(role => role.Id).ToList();
        await SeedAsync();

        Assert.Equal(["Borrower", "Investor", "Admin"], _store.Roles.Select(role => role.Name));
        Assert.Equal(ids, _store.Roles.Select(role => role.Id));
    }

    [Fact]
    public async Task ExistingRole_IsKeptAndTheOthersAreAdded()
    {
        var existing = new IdentityRole(RoleNames.Investor) { NormalizedName = "INVESTOR" };
        _store.Roles.Add(existing);

        await SeedAsync();

        Assert.Equal(3, _store.Roles.Count);
        Assert.Same(existing, Assert.Single(_store.Roles, role => role.Name == RoleNames.Investor));
    }

    [Fact]
    public async Task RefusedRole_IsReportedWithTheReason()
    {
        _store.Refusal = new IdentityError { Code = "StoreRefused", Description = "Refused by the test." };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(SeedAsync);

        Assert.Contains(RoleNames.Borrower, exception.Message);
        Assert.Contains("StoreRefused", exception.Message);
    }

    private async Task SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RoleSeeder>().SeedAsync();
    }

    private sealed class InMemoryRoleStore : IRoleStore<IdentityRole>
    {
        public List<IdentityRole> Roles { get; } = [];

        public IdentityError? Refusal { get; set; }

        public Task<IdentityResult> CreateAsync(IdentityRole role, CancellationToken cancellationToken)
        {
            if (Refusal is not null)
            {
                return Task.FromResult(IdentityResult.Failed(Refusal));
            }

            Roles.Add(role);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<IdentityRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken) =>
            Task.FromResult(Roles.SingleOrDefault(role => role.NormalizedName == normalizedRoleName));

        public Task<string> GetRoleIdAsync(IdentityRole role, CancellationToken cancellationToken) =>
            Task.FromResult(role.Id);

        public Task<string?> GetRoleNameAsync(IdentityRole role, CancellationToken cancellationToken) =>
            Task.FromResult(role.Name);

        public Task SetNormalizedRoleNameAsync(
            IdentityRole role, string? normalizedName, CancellationToken cancellationToken)
        {
            role.NormalizedName = normalizedName;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }

        // The seeder does not use these.
        public Task<IdentityResult> UpdateAsync(IdentityRole role, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IdentityResult> DeleteAsync(IdentityRole role, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IdentityRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<string?> GetNormalizedRoleNameAsync(IdentityRole role, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SetRoleNameAsync(IdentityRole role, string? roleName, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
