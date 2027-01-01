using LoanSource.Application.Accounts;
using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

internal sealed class AccountRegistration(
    ApplicationDbContext context, UserManager<ApplicationUser> users, ILogger<AccountRegistration> logger)
    : IAccountRegistration
{
    public async Task<RegistrationResult> RegisterAsync(
        AccountType accountType, string email, string password, string firstName, string lastName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        firstName = firstName.Trim();
        lastName = lastName.Trim();

        var user = new ApplicationUser { UserName = email, Email = email };
        var (role, profile) = accountType switch
        {
            AccountType.Borrower => (
                RoleNames.Borrower,
                (object)new BorrowerProfile { UserId = user.Id, FirstName = firstName, LastName = lastName }),
            AccountType.Investor => (
                RoleNames.Investor,
                new InvestorProfile { UserId = user.Id, FirstName = firstName, LastName = lastName }),
            _ => throw new ArgumentOutOfRangeException(nameof(accountType), accountType, "Nobody can register this account type.")
        };

        // Identity saves after each step. Leaving this method before the commit, also by an exception, undoes them all.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException)
        {
            // Two requests for one address can both pass Identity's check. The database then refuses the second,
            // because the user name, which is the email address, has a unique index.
            await transaction.RollbackAsync(cancellationToken);
            context.ChangeTracker.Clear();
            if (await users.FindByEmailAsync(email) is null)
            {
                throw;
            }

            return new RegistrationResult(RegistrationStatus.EmailInUse);
        }

        if (!created.Succeeded)
        {
            return Refused(created);
        }

        var inRole = await users.AddToRoleAsync(user, role);
        if (!inRole.Succeeded)
        {
            throw new InvalidOperationException($"The role {role} could not be given to a new account. {inRole}");
        }

        context.Add(profile);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Registered the {AccountType} account {UserId}", accountType, user.Id);
        return new RegistrationResult(RegistrationStatus.Created);
    }

    private static RegistrationResult Refused(IdentityResult result)
    {
        var codes = result.Errors.Select(error => error.Code).ToList();

        // Identity checks the password first, so this answer is the same whether or not the address is in use.
        if (codes.All(code => code.StartsWith("Password", StringComparison.Ordinal)))
        {
            return new RegistrationResult(
                RegistrationStatus.PasswordRejected, result.Errors.Select(error => error.Description).ToList());
        }

        if (codes.Any(code => code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return new RegistrationResult(RegistrationStatus.EmailInUse);
        }

        if (codes.Any(code => code is nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName)))
        {
            return new RegistrationResult(RegistrationStatus.EmailRejected);
        }

        throw new InvalidOperationException($"An account could not be created. {string.Join(", ", codes)}");
    }
}
