using LoanSource.Application.Email;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using LoanSource.Tests.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>
/// The real application with a new, empty database of its own. The application creates the tables and roles as it
/// starts, exactly as on a developer's machine. The database is deleted after the last test.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    private const string Prefix = "LoanSource_Tests_";

    private readonly string _name = Prefix + Guid.NewGuid().ToString("N");
    private WebApplicationFactory<Program>? _application;

    public WebApplicationFactory<Program> Application =>
        _application ?? throw new InvalidOperationException("The test database has not been created.");

    /// <summary>The emails that the application would have sent.</summary>
    internal RecordingEmailSender Emails { get; } = new();

    /// <summary>How many users there were before any test added one.</summary>
    public int UsersAfterStartup { get; private set; }

    public async Task InitializeAsync()
    {
        // xUnit also calls this when every test is skipped.
        if (TestSqlServer.SkipReason is not null)
        {
            return;
        }

        _application = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", TestSqlServer.ConnectionStringFor(_name));
            builder.UseSetting("Database:UpdateOnStartup", "true");
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails));
        });

        // The first use of the services starts the application. It only logs a failed update, so this checks that
        // the tables are there.
        UsersAfterStartup = await RunAsync(services =>
            services.GetRequiredService<ApplicationDbContext>().Users.CountAsync());
    }

    public async Task DisposeAsync()
    {
        if (_application is null)
        {
            return;
        }

        await RunAsync(async services =>
        {
            var database = services.GetRequiredService<ApplicationDbContext>().Database;

            // Never delete anything but the database that this class created.
            Assert.Equal(_name, database.GetDbConnection().Database);
            return await database.EnsureDeletedAsync();
        });
        await _application.DisposeAsync();
    }

    /// <summary>Runs code with its own services and context, as a request would.</summary>
    public async Task<T> RunAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Application.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    /// <summary>Saves a user with a new email address and returns the user's ID.</summary>
    public Task<string> AddUserAsync() => RunAsync(async services =>
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser { UserName = email, Email = email };
        var result = await services.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user);

        Assert.True(result.Succeeded, result.ToString());
        return user.Id;
    });

    /// <summary>Runs a change that the database has to refuse, and returns SQL Server's error number.</summary>
    public async Task<int> RefusedAsync(Func<ApplicationDbContext, Task> change)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => RunAsync(async services =>
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            await change(context);
            return await context.SaveChangesAsync();
        }));

        return Assert.IsType<SqlException>(exception.InnerException).Number;
    }
}

/// <summary>Test classes in this collection share one database and run one after the other.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "Database";
}
