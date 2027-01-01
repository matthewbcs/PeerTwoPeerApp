# Settings and secrets

LoanSource uses the standard ASP.NET Core configuration. Never commit a password, API key or
connection string that contains credentials.

## Where a setting goes

| Kind of setting | Where to put it |
| --- | --- |
| Safe default used everywhere | `src/LoanSource.Web/appsettings.json` |
| Non-secret value that differs in local development | `src/LoanSource.Web/appsettings.Development.json` |
| Secret on your own machine | .NET User Secrets |
| Secret or other value on a server | Environment variable, set by the hosting platform |

`appsettings.Development.json` only holds values that differ from `appsettings.json`.

## Which value wins

Later sources override earlier ones:

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. User Secrets (only when the environment is `Development`)
4. Environment variables
5. Command-line arguments

The environment comes from `ASPNETCORE_ENVIRONMENT`. Visual Studio sets it to `Development` through
`launchSettings.json`. If it is not set, ASP.NET Core uses `Production`.

## Current settings

| Setting | Required | Purpose |
| --- | --- | --- |
| `Application:Name` | Yes | Product name in page titles, the sidebar and the dashboard welcome |
| `Application:PublicUrl` | On a server, when an email is sent | The address that links in emails start with, without a path, such as `https://www.example.com`. In `Development`, the address in the browser is used if this is empty |
| `ConnectionStrings:DefaultConnection` | When the database is used | The SQL Server database. See [Database connection](#database-connection) |
| `Database:UpdateOnStartup` | No | Creates and updates the database when the application starts. Only works in `Development`. See [Database tables](Database.md) |
| `Smtp:*` | When an email is sent | The email server and sender address. See [Email](Email.md) |
| `Logging:LogLevel:*` | No | How much is logged for each category |
| `Logging:Console:*` | No | How console log entries are written. See [Logging and errors](Logging.md) |
| `AllowedHosts` | No | Host names the application answers to. Replace `*` with the real host name when deploying |

The application does not need any secrets on a machine that uses SQL Server Express with Windows sign-in. On a server, `Smtp:Password` is a secret.

## Database connection

The key is `ConnectionStrings:DefaultConnection` in every environment. Only the value changes.

### On your machine

`appsettings.Development.json` points to the default SQL Server instance on your machine and signs in with your
Windows account, so there is no password in it:

```
Server=.;Database=LoanSource;Integrated Security=True;Encrypt=True;TrustServerCertificate=True
```

The dot means the default instance, which Windows Services lists as `SQL Server (MSSQLSERVER)`. SQL Server
Express is often installed as a named instance instead, listed as `SQL Server (SQLEXPRESS)`. For a named
instance or a SQL Server login, do not edit that file. Override the value in User Secrets:

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=LoanSource;Integrated Security=True;Encrypt=True;TrustServerCertificate=True" --project src/LoanSource.Web
```

`TrustServerCertificate=True` accepts the self-signed certificate that a local SQL Server uses. Do not use
it on a server.

### On a server

No value is committed for production. Set the `ConnectionStrings__DefaultConnection` environment variable
to the address of that environment's SQL Server. The code does not depend on the Express edition. Prefer a
sign-in without a password, such as a Windows service account or an Azure managed identity. If you need a
password, keep it in the hosting platform's secret store.

The `dotnet ef` commands use the same setting. See [Database tables](Database.md).

### When it is used

In `Development`, the application updates the database when it starts. If that fails, it logs an error and
starts anyway. See [Database tables](Database.md).

In every other environment it starts without connecting, and starts even if the setting is missing. The first
operation that needs the database then fails with an error that names the setting.

## Secrets on your machine

User Secrets are stored in your user profile, outside the repository. They are not encrypted, so use
them only for development values.

In Visual Studio, right-click the **LoanSource.Web** project and choose **Manage User Secrets**. This
opens a `secrets.json` file that uses the same layout as `appsettings.json`.

Or use the command line from the solution folder:

```
dotnet user-secrets set "Section:Key" "value" --project src/LoanSource.Web
dotnet user-secrets list --project src/LoanSource.Web
dotnet user-secrets remove "Section:Key" --project src/LoanSource.Web
```

To check that it works, set `Application:Name` to another name and restart the application. The new
name appears in the sidebar. Remove it afterwards, because the tests also run in `Development` and
expect the default name.

## Environment variables on a server

Use two underscores in place of each colon. For example, `Application:Name` becomes
`Application__Name`.

PowerShell, for the current window:

```
$env:Application__Name = "LoanSource Test"
```

Bash:

```
export Application__Name="LoanSource Test"
```

## Adding a setting

1. Add it to an options class such as `ApplicationOptions`, with validation attributes and a message
   that names the setting. Never include the value of a secret in the message.
2. For a new section, register the class in `Program.cs` with `ValidateDataAnnotations()` and
   `ValidateOnStart()`. Leave out `ValidateOnStart()` if the application must run without the section, as
   `SmtpOptions` does.
3. If it is not a secret, add a default to `appsettings.json`. If it is a secret, leave it out of every
   `appsettings` file.
4. Add it to the table above.

If a required setting in an options class is missing, the application stops at startup with an `OptionsValidationException`
that names the setting.
