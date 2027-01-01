using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

[Authorize(AccessPolicies.Lending)]
public class LoanRequestsController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
