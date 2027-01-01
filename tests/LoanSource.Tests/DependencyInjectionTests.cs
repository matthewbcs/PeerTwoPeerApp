using LoanSource.Application.Accounts;
using LoanSource.Application.SystemInformation;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>Starts the real application, so these fail if Program.cs stops registering a layer.</summary>
public class DependencyInjectionTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void ExampleService_ResolvesFromWebStartup()
    {
        using var scope = factory.Services.CreateScope();

        var service = scope.ServiceProvider.GetRequiredService<ISystemInfoService>();

        Assert.Equal(DateTime.UtcNow, service.GetSystemInfo().ServerTimeUtc.UtcDateTime, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task HomePage_ShowsDataFromExampleService()
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Borrower);

        var html = await client.GetStringAsync("/");

        Assert.Contains("Server time:", html);
    }
}
