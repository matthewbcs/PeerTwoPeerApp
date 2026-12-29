# Logging and errors

LoanSource uses the logging built into ASP.NET Core. There is no extra logging package.

## Where logs go

| Environment | Format |
| --- | --- |
| Development | Plain text in the console window, and in the Visual Studio Output window |
| Everywhere else | One JSON object per line on the console, for the hosting platform to collect |

The JSON entries include the request path and `TraceId`. Query strings and form values are not logged.
On Windows, warnings and errors also go to the Application event log. The levels and formats are in the
`Logging` section of the `appsettings` files.

## Unhandled exceptions

ASP.NET Core catches and logs every unhandled exception at `Error` level, with its stack trace.

- **Development:** the browser shows the detailed exception page.
- **Everywhere else:** the browser shows a friendly page with status 500 and a reference, but no
  exception details. The reference is the `TraceId` of the log entry, so search the logs for it.

To see the friendly page, open `/Error`.

Controllers do not need a `try`/`catch` just to log an error. Catch an exception only when the code can
do something useful about it.

## Writing log messages

Take an `ILogger<T>` in the constructor and use named placeholders, not string interpolation, so that
each value stays searchable:

```csharp
logger.LogInformation("Loan request {LoanRequestId} submitted", loanRequest.Id);
```

| Level | Use for |
| --- | --- |
| `Debug` | Detail that only helps during development |
| `Information` | A normal business event, such as a submitted loan request |
| `Warning` | Something unexpected that the application recovered from |
| `Error` | An operation that failed |

## What must never be logged

- Passwords, tokens, API keys and connection strings
- Bank account, sort code and card details
- Names, email addresses, phone numbers, postal addresses and dates of birth
- Whole request bodies, forms, view models or entities

Log an internal ID instead. The same applies to exception messages, because they are logged too. Do not
put personal data or secrets in a URL path, and do not turn on `EnableSensitiveDataLogging` in EF Core
outside your own machine.
