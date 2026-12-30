using System.Reflection;

namespace LoanSource.Tests;

/// <summary>
/// Dependencies point inwards: Web -> Infrastructure -> Application -> Domain.
/// Web may also use Application directly.
/// </summary>
public class ProjectBoundaryTests
{
    [Theory]
    [InlineData("LoanSource.Domain")]
    [InlineData("LoanSource.Application", "LoanSource.Domain")]
    [InlineData("LoanSource.Infrastructure", "LoanSource.Application", "LoanSource.Domain")]
    public void Project_OnlyUsesAllowedProjects(string project, params string[] allowed)
    {
        var used = Assembly.Load(project)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("LoanSource."));

        Assert.Empty(used.Except(allowed));
    }

    [Theory]
    [InlineData("LoanSource.Domain")]
    [InlineData("LoanSource.Application")]
    [InlineData("LoanSource.Web")]
    public void OnlyInfrastructure_UsesEntityFramework(string project)
    {
        var used = Assembly.Load(project).GetReferencedAssemblies().Select(reference => reference.Name!);

        Assert.DoesNotContain(used, name => name.StartsWith("Microsoft.EntityFrameworkCore"));
    }

    [Theory]
    [InlineData("LoanSource.Domain")]
    [InlineData("LoanSource.Application")]
    [InlineData("LoanSource.Web")]
    public void OnlyInfrastructure_UsesMailKit(string project)
    {
        var used = Assembly.Load(project).GetReferencedAssemblies().Select(reference => reference.Name!);

        Assert.DoesNotContain(used, name => name is "MailKit" or "MimeKit" or "MimeKit.Core");
    }
}
