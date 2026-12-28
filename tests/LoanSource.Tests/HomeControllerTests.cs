using LoanSource.Web.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Tests;

public class HomeControllerTests
{
    [Fact]
    public void Index_ReturnsDefaultView()
    {
        using var controller = new HomeController();

        var result = Assert.IsType<ViewResult>(controller.Index());

        Assert.Null(result.ViewName);
    }
}
