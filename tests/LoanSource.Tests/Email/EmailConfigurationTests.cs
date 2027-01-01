using LoanSource.Application.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Email;

/// <summary>Checks the email settings and registration through the real application. No email is sent.</summary>
public class EmailConfigurationTests
{
    private static readonly EmailMessage Message = new("borrower@example.com", "Subject", "Body");

    [Fact]
    public async Task MissingSettings_FailOnlyWhenAnEmailIsSent()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Smtp:Host", "");
            builder.UseSetting("Smtp:FromAddress", "");
        });
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");
        response.EnsureSuccessStatusCode();

        var sender = factory.Services.GetRequiredService<IEmailSender>();
        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() => sender.SendAsync(Message));

        Assert.Contains("Smtp:Host is missing", exception.Message);
        Assert.Contains("Smtp:FromAddress is missing", exception.Message);
    }

    [Fact]
    public async Task Sender_CanBeReplacedByATestDouble()
    {
        var recorder = new RecordingEmailSender();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(recorder)));

        await factory.Services.GetRequiredService<IEmailSender>().SendAsync(Message);

        Assert.Same(Message, Assert.Single(recorder.Sent));
    }

    [Fact]
    public void CommittedSettings_HaveNoCredentialsAndNoProductionServer()
    {
        using var factory = new WebApplicationFactory<Program>();
        var folder = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        // Reads the files directly, so a developer's own User Secrets do not affect the result.
        var shared = new ConfigurationBuilder().AddJsonFile(Path.Combine(folder, "appsettings.json")).Build();
        var development = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(folder, "appsettings.Development.json")).Build();

        Assert.Null(shared["Smtp:Host"]);
        Assert.Equal("StartTls", shared["Smtp:Security"]);
        Assert.Equal("localhost", development["Smtp:Host"]);
        foreach (var file in new[] { shared, development })
        {
            Assert.Null(file["Smtp:Username"]);
            Assert.Null(file["Smtp:Password"]);
        }
    }

    [Theory]
    [InlineData("Two\r\nBcc: someone@example.com")]
    [InlineData("Two\nlines")]
    public void Subject_MustBeOneLine(string subject)
    {
        Assert.Throws<ArgumentException>(() => new EmailMessage("borrower@example.com", subject, "Body"));
    }

    [Fact]
    public void MessageText_DoesNotIncludeItsContents()
    {
        Assert.Equal(typeof(EmailMessage).FullName, Message.ToString());
    }
}
