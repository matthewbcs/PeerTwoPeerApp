using System.ComponentModel.DataAnnotations;

namespace LoanSource.Web.Configuration;

/// <summary>The "Application" section of the configuration. Checked when the application starts.</summary>
public sealed class ApplicationOptions
{
    public const string SectionName = "Application";

    /// <summary>The product name shown in page titles and the sidebar.</summary>
    [Required(ErrorMessage = "Application:Name is missing. Set it in appsettings.json, or with the Application__Name environment variable.")]
    public string Name { get; init; } = "";

    /// <summary>
    /// The address that links in emails start with. Needed outside Development, when an email with a link is sent.
    /// </summary>
    [RegularExpression(@"https?://[^/?#\s]+/?", ErrorMessage = "Application:PublicUrl is not valid. Use the site's address without a path, such as https://www.example.com.")]
    public string PublicUrl { get; init; } = "";
}
