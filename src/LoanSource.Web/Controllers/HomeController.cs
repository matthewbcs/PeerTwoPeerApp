using System.Diagnostics;
using LoanSource.Application.SystemInformation;
using LoanSource.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Controllers;

public class HomeController(ISystemInfoService systemInfoService) : Controller
{
    public IActionResult Index()
    {
        return View(systemInfoService.GetSystemInfo());
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
