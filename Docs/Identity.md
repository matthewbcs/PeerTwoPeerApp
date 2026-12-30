# User accounts

LoanSource uses [ASP.NET Core Identity](https://learn.microsoft.com/aspnet/core/security/authentication/identity)
for accounts, passwords and roles. Do not add another password table or hash passwords yourself.

People can sign in and out, but there is no registration page yet, and every page is open to everyone. To create the tables on
your machine, see [Database tables](Database.md).

## Where things are

| Part | Location |
| --- | --- |
| The user, `ApplicationUser` | `src/LoanSource.Infrastructure/Identity` |
| The tables, through `ApplicationDbContext` | `src/LoanSource.Infrastructure/Persistence` |
| Borrower and investor profiles | `src/LoanSource.Domain/Profiles`, mapped in `src/LoanSource.Infrastructure/Persistence/Configurations` |
| Role names, `RoleNames` | `src/LoanSource.Application/Accounts` |
| Creating the roles, `RoleSeeder` | `src/LoanSource.Infrastructure/Identity` |
| Registration and rules | `AddInfrastructure` in `src/LoanSource.Infrastructure/DependencyInjection.cs` |
| Signing in and out, `AccountController` | `src/LoanSource.Web/Controllers`, with its pages in `Views/Account` |
| Authentication and authorization middleware | `src/LoanSource.Web/Program.cs` |

A user's ID is a string, stored as `nvarchar(450)`. Code in `LoanSource.Domain` cannot use
`ApplicationUser`, so it refers to a user by that ID.

## Signing in and out

The sign-in page is `/Account/Login`. A page with `[Authorize]` sends people there and back again afterwards.
Without a page to go back to, they go to the dashboard. An address on another site is ignored.

- Every failed sign-in shows the same message, including for a locked account. Keep it that way, and do not add
  a check that answers faster when there is no account, because both would show which email addresses are registered.
- Signing in lasts until the browser closes, or for 14 days without a visit if it stays open.
- Signing out deletes the cookie in that browser. Other devices stay signed in. The server keeps no list of
  sessions, so a copy of the cookie made earlier works until it expires or the user's security stamp changes.
  Identity checks the stamp every 30 minutes.

Every POST, PUT, PATCH and DELETE in the application needs an antiforgery token. The filter is in `Program.cs`. A
form with `asp-action` includes the token by itself.

New pages for people who are not signed in, such as registration, can use the `_AccountLayout` layout.

## Profiles

An account is a borrower or an investor. `BorrowerProfile` or `InvestorProfile` records which, in its own
table. For now a profile holds only the user's ID and when it was created and last changed. Onboarding
adds the rest.

- The user's ID is the profile's primary key, so a user cannot have two profiles of the same type.
- The database does not stop a user from having one profile of each type. Registration has to create only one.
- An account cannot be deleted while it has a profile. Delete the profile first.
- The database sets `CreatedAtUtc`. Code that changes a profile sets `UpdatedAtUtc`.

## Roles

There are three roles: `Borrower`, `Investor` and `Admin`. In code, use the constants in `RoleNames`, for example
`[Authorize(Roles = RoleNames.Admin)]`. No page checks a role yet, and no account is given one.

After the application updates the database at startup, `RoleSeeder` creates the roles that are missing. It leaves
existing roles alone and never creates an account. Like the database update, this only happens in `Development`.
See [On a live site](Database.md#on-a-live-site).

If it fails, the application logs `The roles could not be created`, with the reason, and starts anyway. It tries
again at the next start.

To add a role, add it to `RoleNames`, including `All`. Renaming one there creates a second role and leaves the old
one, with its users, in the database.

## Rules

These are Identity's defaults, except for the unique email address:

| Rule | Value |
| --- | --- |
| Email address | Each account needs its own |
| Password | At least 6 characters, with an upper-case letter, a lower-case letter, a digit and a symbol |
| Lockout | 5 minutes after 5 wrong passwords |

`AccountController` passes `lockoutOnFailure: true` to `PasswordSignInAsync`. Without it, wrong passwords are not
counted.

Identity checks for unique email addresses in code. The database does not enforce it.
