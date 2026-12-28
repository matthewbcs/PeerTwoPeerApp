using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class BorrowersController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
