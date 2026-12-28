using LoanSource.Application.SystemInformation;
using LoanSource.Web.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace LoanSource.Tests;

public class HomeControllerTests
{
    [Fact]
    public void Index_ReturnsDefaultViewWithSystemInfo()
    {
        using var controller = new HomeController(new StubSystemInfoService());

        var result = Assert.IsType<ViewResult>(controller.Index());

        Assert.Null(result.ViewName);
        Assert.Equal(StubSystemInfoService.Info, result.Model);
    }

    private sealed class StubSystemInfoService : ISystemInfoService
    {
        public static readonly SystemInfo Info = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

        public SystemInfo GetSystemInfo() => Info;
    }
}
