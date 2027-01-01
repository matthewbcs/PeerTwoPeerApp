# LoanSource

LoanSource is an ASP.NET Core MVC application on .NET 10. So far it contains the application foundation:
the page layout, settings, logging, error handling, health checks, the database tables for user accounts, and
pages to create an account, confirm its email address, reset a forgotten password, and sign in and out. The dashboard shows sample data.
Every page except the account pages needs sign-in, and the account's role decides which ones open.

## What you need

- [Git](https://git-scm.com/downloads)
- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). `dotnet --list-sdks` should list
  a version that starts with `10.0`.
- Optional: Visual Studio 2026 (version 18.0 or later), with the **ASP.NET and web development** workload.
  Visual Studio 2022 does not support .NET 10.

- SQL Server Express 2025, installed as the default instance. You need it to create an account and sign in, and so to see the dashboard. The application is set up to
  connect to it with your Windows account. See
  [Database connection](Docs/Configuration.md#database-connection) to use a named instance.

You do not need SQL Server running, a password or an API key to start the application or run its tests. Without SQL
Server, the application logs a database error and can take about 15 seconds longer to start, and the tests that
need a database are skipped.

## Get the code

```
git clone https://github.com/matthewbcs/PeerTwoPeerApp.git
cd PeerTwoPeerApp
```

## Run it in Visual Studio

1. Open `LoanSource.sln`. Visual Studio restores the packages.
2. Right-click the **LoanSource.Web** project and choose **Set as Startup Project**.
3. Choose the **https** profile next to the Start button and press **F5**. If Visual Studio asks to trust
   the development certificate, choose **Yes**.

To run the tests, open **Test > Test Explorer** and choose **Run All Tests**.

## Run it from the command line

Run these from the folder that contains `LoanSource.sln`:

```
dotnet restore
dotnet build
dotnet test
dotnet run --project src/LoanSource.Web --launch-profile https
```

Then open <https://localhost:7056>. Press **Ctrl+C** in the terminal to stop the application.

If the browser warns about the certificate, run `dotnet dev-certs https --trust` once and restart the
browser. To run without HTTPS, use `--launch-profile http` and open <http://localhost:5215>.

To check that the application is running, open <https://localhost:7056/health>. It answers `Healthy`.
<https://localhost:7056/health/ready> does the same when the database works too.

## The database

When you run the application on your machine, it creates the `LoanSource` database and its tables, and applies
new changes to them. It also adds the Borrower, Investor and Admin roles. Your data is kept between runs. This never happens on a live site.
[Database tables](Docs/Database.md) explains how to check the result, what to do if it fails, and how to change
the tables.

## Email

A new account can only sign in after opening the link in its confirmation email. A free tool on your machine
catches the emails and shows them, so you do not need an email account. Start it before you create an account.
[Email](Docs/Email.md) explains how to set it up.

## Settings and secrets

The application runs with the settings in the repository, and needs no secrets yet. When you do need
one, keep it in .NET User Secrets, which are stored outside the repository:

```
dotnet user-secrets set "Section:Key" "value" --project src/LoanSource.Web
```

Never put a secret in an `appsettings` file.
[Settings and secrets](Docs/Configuration.md) lists every setting and explains which value wins.

## Tests

The tests use [xUnit](https://xunit.net). Most of them start the real application in memory and send
requests to it, so they need no running site or browser.

| Test class | Checks |
| --- | --- |
| `AppShellTests` | Every page loads with the shared layout, and every link that a role sees works |
| `AuthorizationTests` | Each role opens only its own pages, and visitors only the public ones |
| `ConfigurationTests` | Settings are read and overridden correctly, and a missing name stops startup |
| `CustomerServiceTests` | Only admins can open the customer service area, and everything in it is protected |
| `CustomerSearchPageTests` | The customer search page checks its input, shows pages of results, and is only for admins |
| `DatabaseConfigurationTests` | The database settings are read correctly, and startup does not need the database |
| `DatabaseStartupTests` | The application updates the database at startup in development only |
| `DependencyInjectionTests` | The services are registered in the real application |
| `ErrorHandlingTests` | Errors are logged once, and users never see exception details |
| `HealthCheckTests` | `/health` and `/health/ready` report healthy and unhealthy correctly |
| `DatabaseIntegrationTests` | The tables and profile rules work in a real SQL Server |
| `AccountAccessIntegrationTests` | Each type of account opens only its own pages, and expired or changed links and locked or unconfirmed accounts are refused, in a real SQL Server |
| `IdentityIntegrationTests` | User accounts and roles work in a real SQL Server |
| `CustomerSearchIntegrationTests` | The customer search finds the right customers by each field, page by page, and never an admin, in a real SQL Server |
| `EmailConfigurationTests` | The email settings are only needed when an email is sent, and hold no secrets |
| `HomeControllerTests` | The dashboard controller passes its data to the view |
| `IdentityConfigurationTests` | User accounts use the application's database and the expected rules |
| `MigrationTests` | The migrations are up to date with the entities |
| `MigrationIntegrationTests` | Customers from before a table change are kept and can still sign in, in a real SQL Server |
| `ProfileModelTests` | Borrower and investor profiles are mapped to the expected tables |
| `ProjectBoundaryTests` | Each project only uses the projects it is allowed to |
| `SmtpEmailSenderTests` | Emails reach a test email server, and failures reveal nothing private |
| `SignInTests` | People can sign in and out, and a failed sign-in never shows whether an account exists |
| `EmailConfirmationTests` | A confirmation link works once and only for its own account, and asking for a new one never shows whether an account exists |
| `PasswordResetTests` | A reset link replaces the password once and only for its own account, and asking for one never shows whether an account exists |
| `RegistrationTests` | The registration page checks its input, requires a first and last name, refuses Admin, and never shows whether an account exists |
| `RegistrationIntegrationTests` | Registration saves the user, role and profile together in a real SQL Server, or nothing, and a forgotten password can be replaced |
| `RoleSeederTests` | Missing roles are created once, and a failure is reported |

The six integration test classes create temporary databases and delete them afterwards. They never use your own.
See [Integration tests](Docs/IntegrationTests.md).

To run one class:

```
dotnet test --filter AppShellTests
```

Some tests print errors on purpose, so go by the summary at the end. If tests fail because the product
name is not `LoanSource`, remove `Application:Name` from your User Secrets. The tests read them too.

## Projects

| Project | Contains |
| --- | --- |
| `src/LoanSource.Web` | Controllers, views, settings and startup |
| `src/LoanSource.Infrastructure` | Code that reaches outside the application, such as the database, user accounts, email and the system clock |
| `src/LoanSource.Application` | Use cases and application services |
| `src/LoanSource.Domain` | Business entities and rules. Borrower and investor profiles so far |
| `tests/LoanSource.Tests` | All automated tests |

Dependencies point inwards: Web, then Infrastructure, then Application, then Domain. Web may also use
Application directly.

## More documentation

- [Settings and secrets](Docs/Configuration.md)
- [Database tables](Docs/Database.md)
- [User accounts](Docs/Identity.md)
- [Email](Docs/Email.md)
- [Logging and errors](Docs/Logging.md)
- [Health checks](Docs/HealthChecks.md)
- [Integration tests](Docs/IntegrationTests.md)
- [Build brief](Docs/LoanSource_Claude_Code_Build_Brief.docx)
- [SQL Server schema](Docs/LoanSource_SQL_Server_Schema.sql)
