using System.Reflection;
using LoanSource.Application.Accounts;
using LoanSource.Web.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LoanSource.Tests;

/// <summary>
/// Starts the real application with different settings. Environment variables affect the whole
/// process, so these tests do not run at the same time as the others.
/// </summary>
[CollectionDefinition(nameof(ConfigurationTests), DisableParallelization = true)]
[Collection(nameof(ConfigurationTests))]
public class ConfigurationTests
{
    private const string NameVariable = "Application__Name";

    [Fact]
    public void EnvironmentVariable_OverridesAppSettings()
    {
        Assert.Equal("LoanSource", ReadName());
        Assert.Equal("From environment", WithNameVariable("From environment", ReadName));
    }

    [Fact]
    public async Task ConfiguredName_IsShownOnThePage()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Application:Name", "Renamed"));
        using var client = factory.CreateClientSignedInAs(RoleNames.Borrower);

        var html = await client.GetStringAsync("/");

        Assert.Contains("<title>Dashboard - Renamed</title>", html);
        Assert.Contains("<span>Renamed</span>", html);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingName_StopsStartupAndNamesTheSetting(string name)
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Application:Name", name));

        var exception = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        Assert.Contains("Application:Name is missing", exception.Message);
    }

    [Theory]
    [InlineData("www.example.com")]
    [InlineData("ftp://www.example.com")]
    [InlineData("https://www.example.com/path")]
    public void InvalidPublicUrl_StopsStartupAndNamesTheSetting(string url)
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Application:PublicUrl", url));

        var exception = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        Assert.Contains("Application:PublicUrl is not valid", exception.Message);
    }

    [Fact]
    public void WebProject_HasUserSecretsConfigured()
    {
        Assert.NotNull(typeof(Program).Assembly.GetCustomAttribute<UserSecretsIdAttribute>());
    }

    private static string ReadName()
    {
        using var factory = new WebApplicationFactory<Program>();
        return factory.Services.GetRequiredService<IOptions<ApplicationOptions>>().Value.Name;
    }

    private static T WithNameVariable<T>(string value, Func<T> action)
    {
        var original = Environment.GetEnvironmentVariable(NameVariable);
        Environment.SetEnvironmentVariable(NameVariable, value);
        try
        {
            return action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(NameVariable, original);
        }
    }
}
