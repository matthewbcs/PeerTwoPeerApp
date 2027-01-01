using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

[Authorize(AccessPolicies.Admin)]
public class AdminController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
