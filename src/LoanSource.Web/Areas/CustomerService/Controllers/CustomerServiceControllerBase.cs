using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Areas.CustomerService.Controllers;

/// <summary>
/// Every controller in the customer service area inherits from this, which puts it in the area and protects all its
/// actions. Keep the work itself in the Application and Infrastructure projects. See Docs/Identity.md.
/// </summary>
[Area(AreaName)]
[Authorize(AccessPolicies.CustomerManagement)]
public abstract class CustomerServiceControllerBase : Controller
{
    public const string AreaName = "CustomerService";
}
