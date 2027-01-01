using LoanSource.Application;
using LoanSource.Infrastructure;
using LoanSource.Infrastructure.Persistence;
using LoanSource.Web.Areas.CustomerService.Controllers;
using LoanSource.Web.Authorization;
using LoanSource.Web.Configuration;
using LoanSource.Web.Controllers;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
// Every POST, PUT, PATCH and DELETE needs an antiforgery token. Forms with asp-action include it by themselves.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAccessPolicies();
builder.Services.AddHealthChecks();

// Bind settings to typed options. ValidateOnStart stops the application from starting with invalid settings.
builder.Services.AddOptions<ApplicationOptions>()
    .BindConfiguration(ApplicationOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

var app = builder.Build();

// Creates and updates the database, including the roles, on a developer's machine. It never runs on a live
// site, even if the setting is turned on there. See Docs/Database.md.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:UpdateOnStartup"))
{
    await app.Services.UpdateDatabaseAsync();
}

// Configure the HTTP request pipeline.
// In Development, ASP.NET Core adds its detailed exception page by itself. Everywhere else, unhandled
// exceptions are logged and the user gets the friendly error page.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(ErrorController.Path);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Reads the sign-in cookie, then applies the access rules. Everything after this needs sign-in unless it allows
// anonymous visitors. The rules are in AccessPolicies.
app.UseAuthentication();
app.UseAuthorization();

app.MapAreaControllerRoute(
    name: "customerService",
    areaName: CustomerServiceControllerBase.AreaName,
    pattern: "CustomerService/{controller=Overview}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// The dashboard is the home page. This keeps /Dashboard working as well; it comes after the
// default route so that generated links use "/".
app.MapControllerRoute(
    name: "dashboard",
    pattern: "Dashboard",
    defaults: new { controller = "Home", action = "Index" });

// Both return only the overall status, so they are safe to call without signing in. See Docs/HealthChecks.md.
// The first shows whether the application is running, the second whether what it depends on works too.
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => !check.Tags.Contains(HealthCheckTags.Ready)
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(HealthCheckTags.Ready)
}).AllowAnonymous();

app.Run();

// Makes the startup class visible to the tests, which start the real application.
public partial class Program;
