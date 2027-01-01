using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LoanSource.Tests;

/// <summary>Checks the Identity setup through the real application. None of these tests need a SQL Server.</summary>
public sealed class IdentityConfigurationTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly IServiceScope _scope;

    public IdentityConfigurationTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=Identity"));
        _scope = _factory.Services.CreateScope();
    }

    private IServiceProvider Services => _scope.ServiceProvider;

    public void Dispose()
    {
        _scope.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData(typeof(UserManager<ApplicationUser>))]
    [InlineData(typeof(RoleManager<IdentityRole>))]
    [InlineData(typeof(SignInManager<ApplicationUser>))]
    public void IdentityService_Resolves(Type service) => Assert.NotNull(Services.GetRequiredService(service));

    [Fact]
    public void Stores_UseTheApplicationsDatabase()
    {
        var context = Services.GetRequiredService<ApplicationDbContext>();

        Assert.Same(context, ContextOf(Services.GetRequiredService<IUserStore<ApplicationUser>>()));
        Assert.Same(context, ContextOf(Services.GetRequiredService<IRoleStore<IdentityRole>>()));
        Assert.True(context.Database.IsSqlServer());
    }

    [Fact]
    public void User_HasTheStringKeyThatTheSchemaExpects()
    {
        var user = Services.GetRequiredService<ApplicationDbContext>().Model.FindEntityType(typeof(ApplicationUser));

        Assert.NotNull(user);
        Assert.Equal("AspNetUsers", user.GetTableName());
        var key = Assert.Single(user.FindPrimaryKey()!.Properties);
        Assert.Equal(typeof(string), key.ClrType);
        Assert.Equal("nvarchar(450)", key.GetColumnType());
    }

    /// <summary>These are the rules that Docs/Identity.md lists.</summary>
    [Fact]
    public void Rules_AreTheDocumentedOnes()
    {
        var options = Services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.True(options.User.RequireUniqueEmail);
        Assert.Empty(options.User.AllowedUserNameCharacters);
        Assert.True(options.SignIn.RequireConfirmedEmail);

        Assert.Equal(6, options.Password.RequiredLength);
        Assert.True(options.Password.RequireUppercase);
        Assert.True(options.Password.RequireLowercase);
        Assert.True(options.Password.RequireDigit);
        Assert.True(options.Password.RequireNonAlphanumeric);

        Assert.True(options.Lockout.AllowedForNewUsers);
        Assert.Equal(5, options.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(5), options.Lockout.DefaultLockoutTimeSpan);

        // The confirmation and password reset emails say this too.
        Assert.Equal(TimeSpan.FromHours(24),
            Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan);
    }

    [Fact]
    public async Task IdentityCookie_IsTheDefaultSignIn()
    {
        var schemes = Services.GetRequiredService<IAuthenticationSchemeProvider>();

        Assert.Equal(IdentityConstants.ApplicationScheme, (await schemes.GetDefaultAuthenticateSchemeAsync())?.Name);
        Assert.Equal(IdentityConstants.ApplicationScheme, (await schemes.GetDefaultChallengeSchemeAsync())?.Name);
    }

    // The EF Core stores have up to ten type parameters, so this reads their Context property by name.
    private static object? ContextOf(object store) => store.GetType().GetProperty("Context")?.GetValue(store);
}
