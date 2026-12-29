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
| `Logging:LogLevel:*` | No | How much is logged for each category |
| `Logging:Console:*` | No | How console log entries are written. See [Logging and errors](Logging.md) |
| `AllowedHosts` | No | Host names the application answers to. Replace `*` with the real host name when deploying |

The application does not need any secrets yet.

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
   `ValidateOnStart()`.
3. If it is not a secret, add a default to `appsettings.json`. If it is a secret, leave it out of every
   `appsettings` file.
4. Add it to the table above.

If a required setting is missing, the application stops at startup with an `OptionsValidationException`
that names the setting.
