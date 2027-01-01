using System.ComponentModel.DataAnnotations;

namespace LoanSource.Web.Models;

/// <summary>What the form for a new password sends. Identity checks the password rules.</summary>
public class ResetPasswordViewModel
{
    /// <summary>From the link. Secret together with the token, so never log them.</summary>
    public string? UserId { get; set; }

    public string? Token { get; set; }

    [Display(Name = "New password")]
    [Required(ErrorMessage = "Enter a new password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Confirm new password")]
    [Required(ErrorMessage = "Enter the new password again.")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
