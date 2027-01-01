# User accounts

LoanSource uses [ASP.NET Core Identity](https://learn.microsoft.com/aspnet/core/security/authentication/identity)
for accounts, passwords and roles. Do not add another password table or hash passwords yourself.

People can create an account, confirm its email address, reset a forgotten password, and sign in and out.
The account's role decides [which pages it can open](#who-can-open-which-page). To create the tables on
your machine, see [Database tables](Database.md).

## Where things are

| Part | Location |
| --- | --- |
| The user, `ApplicationUser` | `src/LoanSource.Infrastructure/Identity` |
| The tables, through `ApplicationDbContext` | `src/LoanSource.Infrastructure/Persistence` |
| Borrower and investor profiles | `src/LoanSource.Domain/Profiles`, mapped in `src/LoanSource.Infrastructure/Persistence/Configurations` |
| Role names, `RoleNames` | `src/LoanSource.Application/Accounts` |
| Creating the roles, `RoleSeeder` | `src/LoanSource.Infrastructure/Identity` |
| Creating accounts, `IAccountRegistration` | `src/LoanSource.Application/Accounts`, implemented in `src/LoanSource.Infrastructure/Identity` |
| Confirming email addresses, `IEmailConfirmation` | `src/LoanSource.Application/Accounts`, implemented in `src/LoanSource.Infrastructure/Identity` |
| Resetting passwords, `IPasswordReset` | `src/LoanSource.Application/Accounts`, implemented in `src/LoanSource.Infrastructure/Identity` |
| Finding customers, `ICustomerSearch` | `src/LoanSource.Application/Customers`, implemented in `src/LoanSource.Infrastructure/Customers` |
| Access rules for pages, `AccessPolicies` | `src/LoanSource.Web/Authorization` |
| Setup and rules | `AddInfrastructure` in `src/LoanSource.Infrastructure/DependencyInjection.cs` |
| The account pages, `AccountController` | `src/LoanSource.Web/Controllers`, with its pages in `Views/Account` |
| Authentication and authorization middleware | `src/LoanSource.Web/Program.cs` |

A user's ID is a string, stored as `nvarchar(450)`. Code in `LoanSource.Domain` cannot use
`ApplicationUser`, so it refers to a user by that ID.

## Creating an account

The registration page is `/Account/Register`. It asks for an account type, a first and last name,
an email address and a password.

- `AccountRegistration` saves the user, one role and the matching profile in one transaction. If any step fails,
  nothing is saved.
- People can only choose from `AccountType`, which has no Admin. Never add it there.
- An email address that is in use gets the same page as a new one, and the existing account is not changed. Keep it
  that way, because a different answer would show which email addresses are registered.
- A new account cannot sign in until its email address is confirmed.

## Confirming an email address

Registration emails a link to `/Account/ConfirmEmail`. To see the email on your own machine, start smtp4dev first, as
[Email](Email.md#see-emails-on-your-machine) explains.

- The link works once, for 24 hours. The token in it comes from Identity.
- Opening the link changes nothing. The button on the page confirms the address, because some email programs open
  every link to check it.
- A link that is wrong, expired or used shows one page for every reason, with a button to get a new link.
- `/Account/ResendConfirmation` sends a new link. It shows the same page whether or not the account exists. An
  account gets at most one email a minute.
- `AccountEmailWorker` looks up the account and sends the email in the background, so that the time a page takes
  does not show whether the account exists. If sending fails, it logs an error, and the person can ask for a new link.
  Emails that are still waiting when the application stops are lost.
- On a server, set `Application:PublicUrl`. Without it no link is sent, and an error is logged. The application does
  not use the address in the request there, because a visitor can change it and so send someone a link to another site.
- The links stop working if ASP.NET Core's
  [data protection keys](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview) are
  lost. Keep them in lasting, shared storage on a server.
- Never log a confirmation link or its token. The token is in the query string, so also leave query strings out of the
  web server's own logs.

## Resetting a forgotten password

**Forgotten your password?** on the sign-in page opens `/Account/ForgotPassword`, which emails a link to
`/Account/ResetPassword`. The points above about the background email, `Application:PublicUrl`, the data protection
keys and logging apply to these links too.

- The page shows the same answer for every email address. Keep it that way, because a different one would show which
  email addresses are registered.
- Only an account with a confirmed email address gets a link, because the others cannot sign in with a new password
  either. An account gets at most one reset email a minute.
- The link works once, for 24 hours. Opening it, or entering a password that does not meet the rules, does not use it
  up. A link that is wrong, expired or used shows one page for every reason.
- A reset changes the account's security stamp. That makes every earlier link fail, and signs the account out in other
  browsers within 30 minutes.
- A reset also ends a lockout that came from wrong passwords. A lockout that lasts longer than that stays.

## Signing in and out

The sign-in page is `/Account/Login`. A page that needs sign-in sends people there and back again afterwards.
Without a page to go back to, they go to the dashboard. An address on another site is ignored.

- Every failed sign-in shows the same message, including for a locked or unconfirmed account. Keep it that way, and do not add
  a check that answers faster when there is no account, because both would show which email addresses are registered.
- Signing in lasts until the browser closes, or for 14 days without a visit if it stays open.
- Signing out deletes the cookie in that browser. Other devices stay signed in. The server keeps no list of
  sessions, so a copy of the cookie made earlier works until it expires or the user's security stamp changes.
  Identity checks the stamp every 30 minutes.

Every POST, PUT, PATCH and DELETE in the application needs an antiforgery token. The filter is in `Program.cs`. A
form with `asp-action` includes the token by itself.

New pages for people who are not signed in can use the `_AccountLayout` layout.

## Who can open which page

| Page | Borrower | Investor | Admin |
| --- | --- | --- | --- |
| Dashboard | Yes | Yes | Yes |
| Borrowers | Yes | No | No |
| Investors | No | Yes | No |
| Loan Requests, Offers, Repayments | Yes | Yes | No |
| Customer Service and everything in it | No | No | Yes |

An account without a role can only open the dashboard. Everyone can open the account pages, the error page and the
health checks.

- The rules are in `AccessPolicies`. A controller uses one with, for example, `[Authorize(AccessPolicies.Borrower)]`.
- A page without a rule needs sign-in, so a new page is never public by accident. Use `[AllowAnonymous]` only for a
  page that everyone may see.
- `AccountController` is public as a whole. Put account pages that need sign-in, such as settings, in another
  controller, because `[AllowAnonymous]` wins over `[Authorize]`.
- The sidebar uses the same rules to hide links. That is only for convenience: the rule on the controller protects
  the page. When you add a page, add its rule in both places.
- Someone who is not signed in goes to the sign-in page. Someone with the wrong role gets `/Account/AccessDenied`,
  with status 403.
- The role is in the sign-in cookie. After a role changes, sign out and in again to use the new one. Until then, the
  old role can keep working for up to 30 minutes.
- Customer service has a rule of its own, `AccessPolicies.CustomerManagement`. Only `Admin` has it. To let another
  role in later, add that role to the rule in `AccessPolicies`. The pages stay as they are.
- A controller in `Areas/CustomerService` must inherit from `CustomerServiceControllerBase`, which applies the rule.
  `CustomerServiceTests` fails if one does not. Add its link to `_CustomerServiceLayout`, which holds the area's menu.
- `/Admin` leads to the customer service area.
- These rules only look at the role. They do not check that a loan or an offer belongs to the person who opens it, so
  pages with real data need that check as well.

## Finding customers

`/CustomerService/Customers` finds borrowers and investors by first, last or full name, email address or phone number,
20 to a page.

- A part of a name, address or number is enough. Every word has to match, in any order.
- Phone numbers are compared by their digits, so `07700 900123` also finds `+44 7700 900123`.
- Nothing is listed until someone searches, and the search needs at least 2 characters.
- Admins are never found, even if the account still has a profile from before. The profile decides the account type.
- The results only hold what is needed to recognise a customer. Keep it that way.
- The search term is in the query string and is private. The application does not log query strings, so also leave them
  out of the web server's own logs.
- Searching by postcode and by investor display name comes with the fields for them.

## Profiles

An account is a borrower or an investor. `BorrowerProfile` or `InvestorProfile` records which, in its own
table. For now a profile holds the customer's first and last name, the user's ID, and when it was created and last
changed. Onboarding adds the rest.

- `FirstName` and `LastName` are the customer's real name. They are private: never show them to another customer, put
  them in a log, or use them as an investor's display name. That needs a field of its own.
- Registration requires both names. They are null for accounts created before it did, so code that reads them has to
  handle that. Those accounts work as before.
- The user's ID is the profile's primary key, so a user cannot have two profiles of the same type.
- The database does not stop a user from having one profile of each type. Registration creates only one.
- An account cannot be deleted while it has a profile. Delete the profile first.
- The database sets `CreatedAtUtc`. Code that changes a profile sets `UpdatedAtUtc`.

## Roles

There are three roles: `Borrower`, `Investor` and `Admin`. In code, use the constants in `RoleNames`, as
`AccessPolicies` does. Registration gives an account
`Borrower` or `Investor`. Nothing in the application gives an account `Admin`.

To try the customer service area on your own machine, register an account, confirm its email address, and run this in SQL Server
Management Studio with your own email address. It replaces the account's role. Then sign out and in again.

```sql
USE LoanSource;
UPDATE AspNetUserRoles
SET RoleId = (SELECT Id FROM AspNetRoles WHERE NormalizedName = N'ADMIN')
WHERE UserId = (SELECT Id FROM AspNetUsers WHERE Email = N'you@example.com');
```

After the application updates the database at startup, `RoleSeeder` creates the roles that are missing. It leaves
existing roles alone and never creates an account. Like the database update, this only happens in `Development`.
See [On a live site](Database.md#on-a-live-site).

If it fails, the application logs `The roles could not be created`, with the reason, and starts anyway. It tries
again at the next start.

To add a role, add it to `RoleNames`, including `All`. Renaming one there creates a second role and leaves the old
one, with its users, in the database.

## Rules

These are Identity's defaults, except for the first three:

| Rule | Value |
| --- | --- |
| Email address | Each account needs its own |
| Signing in | Only after the email address is confirmed |
| User name | The email address, so every character is allowed |
| Password | At least 6 characters, with an upper-case letter, a lower-case letter, a digit and a symbol |
| Lockout | 5 minutes after 5 wrong passwords |

`AccountController` passes `lockoutOnFailure: true` to `PasswordSignInAsync`. Without it, wrong passwords are not
counted.

Identity checks for unique email addresses in code. The database only enforces it through
the user name, which registration sets to the email address.
