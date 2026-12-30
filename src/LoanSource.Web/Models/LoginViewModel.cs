using System.ComponentModel.DataAnnotations;

namespace LoanSource.Web.Models;

/// <summary>What the sign-in form sends.</summary>
public class LoginViewModel
{
    [Display(Name = "Email address")]
    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter an email address, such as name@example.com.")]
    public string Email { get; set; } = "";

    [Display(Name = "Password")]
    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    /// <summary>Where to go afterwards. It comes from the browser, so check that it is local before using it.</summary>
    public string? ReturnUrl { get; set; }
}
