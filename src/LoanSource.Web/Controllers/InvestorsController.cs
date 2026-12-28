using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class InvestorsController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
