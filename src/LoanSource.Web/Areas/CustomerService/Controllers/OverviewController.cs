using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Areas.CustomerService.Controllers;

public class OverviewController : CustomerServiceControllerBase
{
    public IActionResult Index()
    {
        return View();
    }
}
