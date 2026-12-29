namespace LoanSource.Web.Models;

/// <summary>Content for the friendly error page. Never add exception details here.</summary>
/// <param name="Reference">Identifies the matching log entry.</param>
public record ErrorViewModel(string Reference);
