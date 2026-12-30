namespace LoanSource.Infrastructure;

/// <summary>Decide which address reports a health check. See Docs/HealthChecks.md.</summary>
public static class HealthCheckTags
{
    /// <summary>
    /// For something the application depends on, such as the database. It decides whether the application is
    /// ready for requests, not whether it is running.
    /// </summary>
    public const string Ready = "ready";
}
