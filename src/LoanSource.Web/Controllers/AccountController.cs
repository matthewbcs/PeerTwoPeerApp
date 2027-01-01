using LoanSource.Application.Accounts;
using LoanSource.Infrastructure.Identity;
using LoanSource.Web.Configuration;
using LoanSource.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace LoanSource.Web.Controllers;

/// <summary>Creates accounts, confirms their email addresses, resets forgotten passwords, and signs people in and out. The action names match the paths that Identity's cookie uses by default.</summary>
// This wins over [Authorize] on an action, so a page that needs sign-in belongs in another controller.
[AllowAnonymous]
public class AccountController(
    SignInManager<ApplicationUser> signInManager, IAccountRegistration registration,
    IEmailConfirmation emailConfirmation, IPasswordReset passwordReset, IOptions<ApplicationOptions> applicationOptions,
    IWebHostEnvironment environment, ILogger<AccountController> logger) : Controller
{
    /// <summary>The only message for a failed sign-in, so that it never tells which accounts exist.</summary>
    public const string SignInFailed =
        "We could not sign you in. Check your email address and password. " +
        "If you have just registered, confirm your email address first. " +
        "After several failed attempts, wait a few minutes before you try again.";

    // Checked when there is no real password to check, so that the answer takes as long as for a wrong password.
    private static readonly string UnusedPasswordHash =
        new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString());

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (signInManager.IsSignedIn(User))
        {
            return RedirectAfterSignIn(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await PasswordSignInAsync(model.Email, model.Password))
        {
            return RedirectAfterSignIn(model.ReturnUrl);
        }

        ModelState.AddModelError("", SignInFailed);
        return View(model);
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (signInManager.IsSignedIn(User))
        {
            return RedirectAfterSignIn(null);
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken(nameof(Register))]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (signInManager.IsSignedIn(User))
        {
            return RedirectAfterSignIn(null);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await registration.RegisterAsync(
            model.AccountType!.Value, model.Email, model.Password, model.FirstName, model.LastName, cancellationToken);

        switch (result.Status)
        {
            case RegistrationStatus.PasswordRejected:
                // The page shows one message per field.
                ModelState.AddModelError(nameof(model.Password), string.Join(" ", result.PasswordErrors));
                return View(model);

            case RegistrationStatus.EmailRejected:
                ModelState.AddModelError(nameof(model.Email), "This email address cannot be used. Enter another one.");
                return View(model);

            default:
                // The same steps for an address that is in use, so that they never tell which accounts exist.
                QueueConfirmationEmail(model.Email);
                return RedirectToAction(nameof(Registered));
        }
    }

    [HttpGet]
    public IActionResult Registered() => View();

    /// <summary>Opens from the link in the email. It changes nothing: the button on the page does.</summary>
    [HttpGet]
    public IActionResult ConfirmEmail(ConfirmEmailViewModel model)
    {
        HideAddressFromOtherSites();

        return string.IsNullOrEmpty(model.UserId) || string.IsNullOrEmpty(model.Token)
            ? View("ConfirmEmailFailed")
            : View(model);
    }

    [HttpPost]
    [ActionName(nameof(ConfirmEmail))]
    [ReloadOnInvalidAntiforgeryToken(nameof(ConfirmEmail))]
    public async Task<IActionResult> ConfirmEmailPost(ConfirmEmailViewModel model) =>
        await emailConfirmation.ConfirmAsync(model.UserId, model.Token)
            ? RedirectToAction(nameof(EmailConfirmed))
            : View("ConfirmEmailFailed");

    [HttpGet]
    public IActionResult EmailConfirmed() => View();

    [HttpGet]
    public IActionResult ResendConfirmation() => View(new ResendConfirmationViewModel());

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken(nameof(ResendConfirmation))]
    public IActionResult ResendConfirmation(ResendConfirmationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        QueueConfirmationEmail(model.Email);
        return RedirectToAction(nameof(ConfirmationSent));
    }

    [HttpGet]
    public IActionResult ConfirmationSent() => View();

    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken(nameof(ForgotPassword))]
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (FindPublicAddress(nameof(ResetPassword)) is { } page)
        {
            passwordReset.QueueEmail(model.Email, page);
        }

        return RedirectToAction(nameof(PasswordResetSent));
    }

    [HttpGet]
    public IActionResult PasswordResetSent() => View();

    /// <summary>Opens from the link in the email. Opening it does not use the link up.</summary>
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? userId, string? token)
    {
        HideAddressFromOtherSites();

        return await passwordReset.IsLinkValidAsync(userId, token)
            ? View(new ResetPasswordViewModel { UserId = userId, Token = token })
            : View("ResetPasswordFailed");
    }

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken(nameof(ResetPassword))]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await passwordReset.ResetAsync(model.UserId, model.Token, model.Password);

        switch (result.Status)
        {
            case PasswordResetStatus.Succeeded:
                return RedirectToAction(nameof(PasswordChanged));

            case PasswordResetStatus.PasswordRejected:
                // The page shows one message per field.
                ModelState.AddModelError(nameof(model.Password), string.Join(" ", result.PasswordErrors));
                return View(model);

            default:
                return View("ResetPasswordFailed");
        }
    }

    [HttpGet]
    public IActionResult PasswordChanged() => View();

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();

        return RedirectToAction(nameof(Login));
    }

    /// <summary>Opens instead of a page that the account's role does not allow. It does not name that page.</summary>
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;

        return View();
    }

    /// <summary>
    /// For pages with a token in their address. The antiforgery token in their forms already keeps them out of caches.
    /// </summary>
    private void HideAddressFromOtherSites() => Response.Headers["Referrer-Policy"] = "no-referrer";

    private void QueueConfirmationEmail(string email)
    {
        if (FindPublicAddress(nameof(ConfirmEmail)) is { } page)
        {
            emailConfirmation.QueueEmail(email, page);
        }
    }

    /// <summary>The full address of an account page, for a link in an email. Null when the site's address is not set.</summary>
    private Uri? FindPublicAddress(string action)
    {
        var site = applicationOptions.Value.PublicUrl;
        if (site.Length == 0)
        {
            // The address in a request comes from the visitor, who could make the link in someone else's email go
            // to another site and collect the token. So it is only used on a developer's machine.
            if (!environment.IsDevelopment())
            {
                logger.LogError(
                    "An account email was not sent, because Application:PublicUrl is missing. See Docs/Configuration.md");
                return null;
            }

            site = $"{Request.Scheme}://{Request.Host}";
        }

        return new Uri(new Uri(site), Url.Action(action));
    }

    private async Task<bool> PasswordSignInAsync(string email, string password)
    {
        var users = signInManager.UserManager;
        var user = await users.FindByEmailAsync(email);

        // Identity does not check the password in these cases, which would make the answer noticeably faster.
        if (user?.PasswordHash is null || !await signInManager.CanSignInAsync(user) || await users.IsLockedOutAsync(user))
        {
            users.PasswordHasher.VerifyHashedPassword(user ?? new ApplicationUser(), UnusedPasswordHash, password);
            return false;
        }

        // The cookie lasts until the browser closes. Wrong passwords count towards the lockout.
        var result = await signInManager.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded;
    }

    /// <summary>Goes to the dashboard unless the return URL is a page on this site.</summary>
    private IActionResult RedirectAfterSignIn(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Home");

    /// <summary>
    /// A form goes out of date when the person signs in or out in another tab. This refuses it as usual, but
    /// opens the given page, or the dashboard when signed in, instead of an empty error page.
    /// </summary>
    private sealed class ReloadOnInvalidAntiforgeryTokenAttribute(string action = nameof(Login)) : Attribute, IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is IAntiforgeryValidationFailedResult)
            {
                context.Result = new RedirectToActionResult(action, "Account", null);
            }
        }

        public void OnResultExecuted(ResultExecutedContext context)
        {
        }
    }
}
