using System.ComponentModel.DataAnnotations;
using LoanSource.Application.Accounts;
using LoanSource.Application.Customers;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LoanSource.Web.Models;

/// <summary>What the customer search form sends, and the customers that it found.</summary>
public class CustomerSearchViewModel
{
    // An email address has up to 256 characters.
    [Display(Name = "Name, email address or phone number")]
    [Required(ErrorMessage = "Enter a name, an email address or a phone number.")]
    [StringLength(256, MinimumLength = 2, ErrorMessage = "Enter between {2} and {1} characters.")]
    public string? Search { get; set => field = value?.Trim(); }

    /// <summary>Null for borrowers and investors.</summary>
    [Display(Name = "Account type")]
    public AccountType? AccountType { get; set; }

    public int PageNumber { get; set; } = 1;

    /// <summary>Null until there is a search.</summary>
    [BindNever]
    public CustomerSearchPage? Results { get; set; }
}
