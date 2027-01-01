using System.Diagnostics;
using LoanSource.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

/// <summary>
/// Shows the friendly error page. It has no dependencies, so it still works when the service that
/// caused the error cannot be created.
/// </summary>
// It also shows errors from forms, whatever is wrong with their antiforgery token.
[IgnoreAntiforgeryToken]
[AllowAnonymous]
public class ErrorController : Controller
{
    public const string Path = "/Error";

    // No [HttpGet]: the exception handler keeps the HTTP method of the request that failed.
    [Route(Path)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index()
    {
        // The trace ID is also on the log entry for the exception.
        var reference = Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier;

        return View("Error", new ErrorViewModel(reference));
    }
}
