using System.ComponentModel.DataAnnotations;
using LoanSource.Application.Accounts;
using LoanSource.Domain.Profiles;

namespace LoanSource.Web.Models;

/// <summary>What the registration form sends. Identity checks the password rules.</summary>
public class RegisterViewModel
{
    [Display(Name = "Account type")]
    [Required(ErrorMessage = "Choose whether you want to borrow or invest.")]
    public AccountType? AccountType { get; set; }

    [Display(Name = "First name")]
    [Required(ErrorMessage = "Enter your first name.")]
    [StringLength(PersonName.MaxLength, ErrorMessage = "Enter a first name with at most {1} characters.")]
    public string FirstName { get; set; } = "";

    [Display(Name = "Last name")]
    [Required(ErrorMessage = "Enter your last name.")]
    [StringLength(PersonName.MaxLength, ErrorMessage = "Enter a last name with at most {1} characters.")]
    public string LastName { get; set; } = "";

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
