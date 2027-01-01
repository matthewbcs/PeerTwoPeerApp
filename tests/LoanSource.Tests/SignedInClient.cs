using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LoanSource.Tests;

/// <summary>
/// Opens pages as someone with a role, without an account or a database. The application reads the cookie as usual.
/// To test signing in itself, use <see cref="SignInBrowser"/>.
/// </summary>
internal static class SignedInClient
{
    public const string UserName = "signed-in@example.com";

    /// <param name="role">Null for an account without a role.</param>
    public static HttpClient CreateClientSignedInAs(this WebApplicationFactory<Program> factory, string? role)
    {
        var scheme = IdentityConstants.ApplicationScheme;
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(scheme);

        List<Claim> claims = [new(ClaimTypes.NameIdentifier, "1"), new(ClaimTypes.Name, UserName)];
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        // Identity checks the account in the database once the cookie is 30 minutes old.
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, scheme)),
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow },
            scheme);

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }
}
