using System.ComponentModel.DataAnnotations;
using LoanSource.Application.Accounts;

namespace LoanSource.Web.Models;

/// <summary>What the registration form sends. Identity checks the password rules.</summary>
public class RegisterViewModel
{
    [Display(Name = "Account type")]
    [Required(ErrorMessage = "Choose whether you want to borrow or invest.")]
    public AccountType? AccountType { get; set; }

    // The database keeps up to 256 characters.
    [Display(Name = "Email address")]
    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter an email address, such as name@example.com.")]
    [StringLength(256, ErrorMessage = "Enter an email address with at most 256 characters.")]
    public string Email { get; set; } = "";

    [Display(Name = "Password")]
    [Required(ErrorMessage = "Enter a password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Confirm password")]
    [Required(ErrorMessage = "Enter the password again.")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
