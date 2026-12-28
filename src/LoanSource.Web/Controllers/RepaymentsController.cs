using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class RepaymentsController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
