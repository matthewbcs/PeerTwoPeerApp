# Health checks

`/health` shows whether the application is running. It needs no sign-in and never returns more than one
word, so it does not reveal settings, versions, server names or error details.

| Status code | Body | Meaning |
| --- | --- | --- |
| 200 | `Healthy` | The application is running and every check passed |
| 200 | `Degraded` | The application works, but a check reported a problem |
| 503 | `Unhealthy` | A check failed |

There are no individual checks yet, so a running application always answers `Healthy`.

## Checking it locally

Start the application and open <https://localhost:7056/health> (`https` profile) or
<http://localhost:5215/health> (`http` profile). With IIS Express, use <https://localhost:44386/health>.

From PowerShell:

```
curl.exe -i https://localhost:7056/health
```

## Monitoring a server

Use the `https` address. When the application has an HTTPS port configured, a plain `http` request is
redirected, and some monitoring tools count a redirect as a failure.

## Adding a check

When the application starts to use a database or an external service, add a check for it to
`AddHealthChecks()` in `Program.cs`. A check that fails is logged with its exception, so follow the
rules in [Logging.md](Logging.md) and keep secrets out of its messages. Keep the default response, which
leaves out the names and details of the checks.
