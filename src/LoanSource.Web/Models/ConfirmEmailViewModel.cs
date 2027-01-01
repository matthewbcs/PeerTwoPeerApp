namespace LoanSource.Web.Models;

/// <summary>The values in a confirmation link. They are secret, so never log them.</summary>
public class ConfirmEmailViewModel
{
    public string? UserId { get; set; }

    public string? Token { get; set; }
}
