using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LoanSource.Tests;

/// <summary>Fills in the registration, confirmation, password reset, sign-in and sign-out forms as a browser would, with cookies and antiforgery tokens.</summary>
public sealed class SignInBrowser(WebApplicationFactory<Program> factory) : IDisposable
{
    public HttpClient Client { get; } =
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public void Dispose() => Client.Dispose();

    public static string LoginUrl(string? returnUrl) =>
        "/Account/Login" + (returnUrl is null ? "" : $"?ReturnUrl={Uri.EscapeDataString(returnUrl)}");

    public Task<string> GetHtmlAsync(string url) => Client.GetStringAsync(url);

    public async Task<HttpResponseMessage> SignInAsync(string email, string password, string? returnUrl = null)
    {
        var html = await GetHtmlAsync(LoginUrl(returnUrl));
        var hidden = Regex.Match(html, "name=\"ReturnUrl\" value=\"([^\"]*)\"").Groups[1].Value;

        return await Client.PostAsync("/Account/Login", new FormUrlEncodedContent(
        [
            new("Email", email),
            new("Password", password),
            new("ReturnUrl", WebUtility.HtmlDecode(hidden)),
            new("__RequestVerificationToken", TokenIn(html))
        ]));
    }

    /// <summary>The names that new accounts get by default. They are unusual, so a page that shows them is noticed.</summary>
    public const string FirstName = "Ottoline";
    public const string LastName = "Featherstonehaugh";

    /// <param name="extra">Fields that the form does not have, as someone could add them by hand.</param>
    public async Task<HttpResponseMessage> RegisterAsync(
        string accountType, string email, string password, string? confirm = null,
        string firstName = FirstName, string lastName = LastName, params KeyValuePair<string, string>[] extra) =>
        await Client.PostAsync("/Account/Register", new FormUrlEncodedContent(
        [
            new("AccountType", accountType),
            new("FirstName", firstName),
            new("LastName", lastName),
            new("Email", email),
            new("Password", password),
            new("ConfirmPassword", confirm ?? password),
            new("__RequestVerificationToken", TokenIn(await GetHtmlAsync("/Account/Register"))),
            .. extra
        ]));

    public async Task<HttpResponseMessage> ResendConfirmationAsync(string email) =>
        await Client.PostAsync("/Account/ResendConfirmation", new FormUrlEncodedContent(
        [
            new("Email", email),
            new("__RequestVerificationToken", TokenIn(await GetHtmlAsync("/Account/ResendConfirmation")))
        ]));

    /// <summary>Opens the link from a confirmation email and presses the button on the page.</summary>
    public async Task<HttpResponseMessage> ConfirmEmailAsync(Uri link)
    {
        var html = await GetHtmlAsync(link.PathAndQuery);

        return await Client.PostAsync("/Account/ConfirmEmail", new FormUrlEncodedContent(
        [
            new("UserId", HiddenValue(html, "UserId")),
            new("Token", HiddenValue(html, "Token")),
            new("__RequestVerificationToken", TokenIn(html))
        ]));
    }

    public async Task<HttpResponseMessage> ForgotPasswordAsync(string email) =>
        await Client.PostAsync("/Account/ForgotPassword", new FormUrlEncodedContent(
        [
            new("Email", email),
            new("__RequestVerificationToken", TokenIn(await GetHtmlAsync("/Account/ForgotPassword")))
        ]));

    /// <summary>Opens the link from a password reset email and sends the form on the page.</summary>
    public async Task<HttpResponseMessage> ResetPasswordAsync(Uri link, string password, string? confirm = null) =>
        await SendResetFormAsync(await GetHtmlAsync(link.PathAndQuery), password, confirm);

    /// <param name="html">The page with the form, which can be older than the link's last use.</param>
    public async Task<HttpResponseMessage> SendResetFormAsync(string html, string password, string? confirm = null) =>
        await Client.PostAsync("/Account/ResetPassword", new FormUrlEncodedContent(
        [
            new("UserId", HiddenValue(html, "UserId")),
            new("Token", HiddenValue(html, "Token")),
            new("Password", password),
            new("ConfirmPassword", confirm ?? password),
            new("__RequestVerificationToken", TokenIn(html))
        ]));

    public async Task<HttpResponseMessage> SignOutAsync() =>
        await Client.PostAsync("/Account/Logout", new FormUrlEncodedContent(
            [new("__RequestVerificationToken", TokenIn(await GetHtmlAsync("/")))]));

    /// <summary>Only people who are signed in can open the dashboard.</summary>
    public async Task AssertSignedOutAsync()
    {
        using var response = await Client.GetAsync("/");
        Assert.Contains("/Account/Login", RedirectOf(response));
    }

    private static string HiddenValue(string html, string name) =>
        WebUtility.HtmlDecode(Regex.Match(html, $"name=\"{name}\" value=\"([^\"]*)\"").Groups[1].Value);

    public static string TokenIn(string html)
    {
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return token;
    }

    public static string SessionCookieOf(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith(".AspNetCore.Identity.Application="));

    public static string RedirectOf(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }
}
