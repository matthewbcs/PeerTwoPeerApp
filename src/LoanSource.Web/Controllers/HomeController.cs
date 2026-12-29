using LoanSource.Application.SystemInformation;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class HomeController(ISystemInfoService systemInfoService) : Controller
{
    public IActionResult Index()
    {
        return View(systemInfoService.GetSystemInfo());
    }
}
