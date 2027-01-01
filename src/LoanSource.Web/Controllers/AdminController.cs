using LoanSource.Web.Areas.CustomerService.Controllers;
using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

[Authorize(AccessPolicies.Admin)]
public class AdminController : Controller
{
    /// <summary>Customer service is the only admin work so far, so the old address leads there.</summary>
    public IActionResult Index()
    {
        return RedirectToAction("Index", "Overview", new { area = CustomerServiceControllerBase.AreaName });
    }
}
