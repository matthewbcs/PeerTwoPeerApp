using LoanSource.Application.Customers;
using LoanSource.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Web.Areas.CustomerService.Controllers;

public class CustomersController(ICustomerSearch customers) : CustomerServiceControllerBase
{
    /// <summary>Shows the search form, and the customers once something is searched for.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CustomerSearchViewModel model, CancellationToken cancellationToken)
    {
        // Nothing has been sent yet, so there is nothing to complain about.
        if (!Request.Query.ContainsKey(nameof(model.Search)))
        {
            ModelState.Clear();
            return View(model);
        }

        // Someone changed the address by hand. The first page is a fine answer to that.
        ModelState.Remove(nameof(model.PageNumber));

        if (ModelState.IsValid)
        {
            model.Results = await customers.SearchAsync(
                model.Search!, model.AccountType, model.PageNumber, cancellationToken);
        }

        return View(model);
    }
}
