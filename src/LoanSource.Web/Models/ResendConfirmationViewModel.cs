using System.ComponentModel.DataAnnotations;

namespace LoanSource.Web.Models;

/// <summary>What the form for a new confirmation link sends.</summary>
public class ResendConfirmationViewModel
{
    [Display(Name = "Email address")]
    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter an email address, such as name@example.com.")]
    [StringLength(256, ErrorMessage = "Enter an email address with at most 256 characters.")]
    public string Email { get; set; } = "";
}
