using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

[Authorize(AccessPolicies.Investor)]
public class InvestorsController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
