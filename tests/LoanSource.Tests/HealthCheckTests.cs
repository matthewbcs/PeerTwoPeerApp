using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LoanSource.Tests;

public class HealthCheckTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task RunningApplication_IsHealthy(string environment)
    {
        using var factory = CreateApp(environment);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task FailingCheck_IsUnhealthyWithoutDetails(string environment)
    {
        using var factory = CreateApp(environment, services => services.AddHealthChecks()
            .AddCheck("failing", () => throw new InvalidOperationException("Server=internal-server")));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("Production", UnreachableServer)]
    [InlineData("Development", UnreachableServer)]
    [InlineData("Production", "")]
    [InlineData("Development", "")]
    public async Task UnavailableDatabase_IsNotReadyButStillRunning(string environment, string connectionString)
    {
        using var factory = CreateApp(environment, connectionString: connectionString);
        using var client = factory.CreateClient();

        using var ready = await client.GetAsync("/health/ready");
        using var running = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("text/plain", ready.Content.Headers.ContentType?.MediaType);
        Assert.True(ready.Headers.CacheControl?.NoStore);
        // The whole body, so no server name, password or error detail can be in it.
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, running.StatusCode);
    }

    // Nothing listens on port 1, so the connection is refused at once.
    private const string UnreachableServer =
        "Server=127.0.0.1,1;Database=Secret;User ID=someone;Password=not-a-real-one;Connect Timeout=1";

    private static WebApplicationFactory<Program> CreateApp(
        string environment, Action<IServiceCollection>? configureServices = null, string? connectionString = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            if (connectionString is not null)
            {
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            }

            builder.ConfigureTestServices(services => configureServices?.Invoke(services));
        });
}
