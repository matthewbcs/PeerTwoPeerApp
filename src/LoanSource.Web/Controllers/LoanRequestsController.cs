using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class LoanRequestsController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
