using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Areas.CustomerService.Controllers;

public class CustomersController : CustomerServiceControllerBase
{
    public IActionResult Index()
    {
        return View();
    }
}
