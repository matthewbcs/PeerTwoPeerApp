# Email

LoanSource sends account emails through `IEmailSender`, in `LoanSource.Application`. The code that talks to the
email server is in `LoanSource.Infrastructure` and uses [MailKit](https://github.com/jstedfast/MailKit).

Registration sends a link to [confirm the email address](Identity.md#confirming-an-email-address). The sign-in page
can send a link to [reset a forgotten password](Identity.md#resetting-a-forgotten-password).

## See emails on your machine

In `Development`, the application sends every email to `localhost`, port `2525`.
[smtp4dev](https://github.com/rnwood/smtp4dev) is a free tool that catches them there and shows them in a web
page. It never passes them on, so you can use any address.

Install it once:

```
dotnet tool install --global Rnwood.Smtp4dev
```

Start it when you want to see emails, and leave the window open:

```
smtp4dev --smtpport=2525 --urls=http://localhost:5000 --allowremoteconnections-
```

Then open <http://localhost:5000>.

Without it, the application still runs. Only sending an email fails: the log shows `An account email could not be
sent`, with `network error ConnectionRefused`. Start the tool, then choose **Get a new link** or **Forgotten your
password?** on the sign-in page.

## Settings

| Setting | Required | Purpose |
| --- | --- | --- |
| `Smtp:Host` | Yes | Address of the email server |
| `Smtp:Port` | Yes | `587` unless changed |
| `Smtp:Security` | No | `StartTls` (usually port 587), `Tls` (usually port 465) or `None`. `StartTls` unless changed |
| `Smtp:FromAddress` | Yes | The address emails come from. The provider must allow you to use it |
| `Smtp:FromName` | No | The name shown next to that address |
| `Smtp:Username` | No | Sign-in for the email server. Set it together with the password |
| `Smtp:Password` | No | **Secret.** Never put it in an `appsettings` file |

With `StartTls` or `Tls`, nothing is sent if the connection cannot be encrypted. A user name and password are
refused with `None`.

The settings are checked when an email is sent, not when the application starts. If one is missing or not valid,
sending fails with an error that names it.

### On a server

No email provider has been chosen yet. When there is one, set these environment variables on the server:

```
Smtp__Host
Smtp__FromAddress
Smtp__Username
Smtp__Password
```

Links in emails also need `Application__PublicUrl`. See [Settings and secrets](Configuration.md#current-settings).

To try a real provider from your own machine, set the same values in User Secrets, plus `Smtp:Port` and
`Smtp:Security`, because the development settings change those. This sends real emails.
See [Settings and secrets](Configuration.md).

## Send an email from code

Take an `IEmailSender` in the constructor:

```csharp
await emailSender.SendAsync(new EmailMessage(user.Email, "Reset your password", textBody, htmlBody), cancellationToken);
```

- Every failure is an `EmailDeliveryException`. Its message is safe to log.
- The sender does not log. If you do not catch the exception, the application logs it and shows the error page.
  If you catch it, log it. See [Logging and errors](Logging.md).
- Do not log the email address, the subject or the body. The body can contain a sign-in link.
- Encode any value that a user typed before adding it to the HTML body.
- Success means the email server accepted the email, not that it arrived.
- It waits up to 30 seconds for the server.
- If sending depends on whether an account exists, do it outside the request, as `AccountEmailWorker` does.
  Otherwise the time that a page takes shows which email addresses are registered.

## Tests

`dotnet test` never sends a real email. `SmtpEmailSenderTests` uses a small server inside the test. To test a page
that sends an email, replace `IEmailSender` with `RecordingEmailSender`, as `EmailConfirmationTests` does.
