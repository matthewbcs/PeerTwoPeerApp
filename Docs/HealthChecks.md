# Health checks

| Address | Shows |
| --- | --- |
| `/health` | Whether the application is running. It does not use the database |
| `/health/ready` | Whether the application can also connect to its database and run a query |

They need no sign-in and never return more than one word, so they do not reveal settings, versions, server
names or error details.

| Status code | Body | Meaning |
| --- | --- | --- |
| 200 | `Healthy` | The application is running and every check passed |
| 200 | `Degraded` | The application works, but a check reported a problem |
| 503 | `Unhealthy` | A check failed |

When the database is unavailable, `/health/ready` answers `Unhealthy` and `/health` still answers `Healthy`.
The reason is in the application's log, in the entry that starts with `Health check database`. The check gives up
after 5 seconds, and the entry then only says that a task was canceled. That usually means that the server does not respond
or that the database does not exist yet. The check does not look at whether the tables are up to date.

## Checking it locally

Start the application and open <https://localhost:7056/health> (`https` profile) or
<http://localhost:5215/health> (`http` profile). With IIS Express, use <https://localhost:44386/health>.
Add `/ready` to check the database too.

From PowerShell:

```
curl.exe -i https://localhost:7056/health
```

## Monitoring a server

Use `/health` to decide whether to restart the application, and `/health/ready` to decide whether to send it
visitors. Restarting does not fix a database that is down.

Use the `https` address. When the application has an HTTPS port configured, a plain `http` request is
redirected, and some monitoring tools count a redirect as a failure.

## Adding a check

When the application starts to use an external service, add a check for it next to the database check in
`AddInfrastructure`, with the `HealthCheckTags.Ready` tag. A check without that tag counts towards `/health` instead. A
check that fails is logged with its exception, so follow the rules in [Logging.md](Logging.md) and keep secrets
out of its messages. Keep the default response, which
leaves out the names and details of the checks.
