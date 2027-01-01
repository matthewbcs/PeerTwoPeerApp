using System.Net;
using System.Text.RegularExpressions;
using LoanSource.Application.Accounts;
using LoanSource.Application.SystemInformation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LoanSource.Tests;

/// <summary>Starts the real application with an extra controller that always fails.</summary>
public class ErrorHandlingTests
{
    public const string ExceptionMessage = "Internal detail from the exception";

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Production_ShowsFriendlyPageWithoutExceptionDetails(string method)
    {
        using var app = new FailingApp("Production");

        using var response = await app.SendAsync(method);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Sorry, we could not complete your request", html);
        Assert.DoesNotContain(ExceptionMessage, html);
        Assert.DoesNotContain(nameof(InvalidOperationException), html);
        Assert.DoesNotContain(nameof(FailingController), html);
    }

    [Fact]
    public async Task Production_LogsExceptionOnceWithReferenceFromThePage()
    {
        using var app = new FailingApp("Production");

        using var response = await app.SendAsync("GET");
        var html = await response.Content.ReadAsStringAsync();

        var entry = Assert.Single(app.Log, entry => entry.Exception is not null);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(ExceptionMessage, entry.Exception!.Message);

        var reference = Regex.Match(html, "<code>([0-9a-f]{32})</code>").Groups[1].Value;
        Assert.NotEmpty(reference);
        Assert.Contains($"TraceId:{reference}", entry.Scopes);
        Assert.Contains("RequestPath:/test/fail", entry.Scopes);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task SubmittedValues_AreNotLogged(string environment)
    {
        using var app = new FailingApp(environment);

        using var response = await app.SendAsync("POST");

        Assert.Contains(app.Log, entry => entry.Exception is not null);
        Assert.DoesNotContain(app.Log, entry => entry.ToString().Contains("secret-"));
    }

    [Fact]
    public async Task Production_ShowsFriendlyPageWhenAServiceCannotBeCreated()
    {
        using var app = new FailingApp("Production", services =>
            services.AddScoped<ISystemInfoService>(_ => throw new InvalidOperationException(ExceptionMessage)));

        using var response = await app.SendAsync("GET", "/", signedIn: true);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Sorry, we could not complete your request", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Development_ShowsExceptionDetails()
    {
        using var app = new FailingApp("Development");

        using var response = await app.SendAsync("GET");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains(ExceptionMessage, await response.Content.ReadAsStringAsync());
        Assert.Single(app.Log, entry => entry.Exception is not null);
    }

    private sealed class FailingApp : IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly RecordingLoggerProvider _logs = new();

        public FailingApp(string environment, Action<IServiceCollection>? configureServices = null)
        {
            _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                if (environment == "Production")
                {
                    // Opening a page while signed in needs the setting, but not the database.
                    builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=Errors");
                }

                builder.ConfigureLogging(logging => logging.AddProvider(_logs));
                builder.ConfigureTestServices(services =>
                {
                    services.AddControllers().AddApplicationPart(typeof(FailingController).Assembly);
                    configureServices?.Invoke(services);
                });
            });
        }

        public IReadOnlyCollection<LogEntry> Log => _logs.Entries;

        /// <summary>Sends values that must never be logged along with the request.</summary>
        public async Task<HttpResponseMessage> SendAsync(string method, string path = "/test/fail", bool signedIn = false)
        {
            using var client = signedIn
                ? _factory.CreateClientSignedInAs(RoleNames.Borrower)
                : _factory.CreateClient();
            using var request = new HttpRequestMessage(new HttpMethod(method), $"{path}?token=secret-token");
            if (method == "POST")
            {
                request.Content = new FormUrlEncodedContent([new("Password", "secret-password")]);
            }

            return await client.SendAsync(request);
        }

        public void Dispose() => _factory.Dispose();
    }
}

/// <summary>Only added to the application by <see cref="ErrorHandlingTests"/>. MVC ignores nested classes.</summary>
[Route("test/fail")]
// The POST has no antiforgery token, because these tests are about the error itself.
[IgnoreAntiforgeryToken]
// Visitors must get the error page too, not the sign-in page.
[AllowAnonymous]
public class FailingController : Controller
{
    public IActionResult Index() => throw new InvalidOperationException(ErrorHandlingTests.ExceptionMessage);
}
