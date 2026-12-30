using LoanSource.Infrastructure.Identity;
using LoanSource.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LoanSource.Web.Controllers;

/// <summary>Signs people in and out. The action names match the paths that Identity's cookie uses by default.</summary>
public class AccountController(SignInManager<ApplicationUser> signInManager) : Controller
{
    /// <summary>The only message for a failed sign-in, so that it never tells which accounts exist.</summary>
    public const string SignInFailed =
        "We could not sign you in. Check your email address and password. " +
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

    [HttpPost]
    [ReloadOnInvalidAntiforgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();

        return RedirectToAction(nameof(Login));
    }

    private async Task<bool> PasswordSignInAsync(string email, string password)
    {
        var users = signInManager.UserManager;
        var user = await users.FindByEmailAsync(email);

        // Identity does not check the password in these cases, which would make the answer noticeably faster.
        if (user?.PasswordHash is null || await users.IsLockedOutAsync(user))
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
    /// shows the sign-in page, or the dashboard when signed in, instead of an empty error page.
    /// </summary>
    private sealed class ReloadOnInvalidAntiforgeryTokenAttribute : Attribute, IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is IAntiforgeryValidationFailedResult)
            {
                context.Result = new RedirectToActionResult(nameof(Login), "Account", null);
            }
        }

        public void OnResultExecuted(ResultExecutedContext context)
        {
        }
    }
}
