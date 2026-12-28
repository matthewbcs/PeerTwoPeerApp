using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class OffersController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
