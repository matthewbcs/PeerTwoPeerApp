# Integration tests

The tests in `tests/LoanSource.Tests/Integration` use a real SQL Server. They check the tables, the profile rules,
user accounts, registration, email confirmation, password resets, the roles, which pages each type of account can
open, the customer search, and `/health/ready`. Emails are kept in memory, so nothing is sent.

They never use your `LoanSource` database. Each run creates databases named `LoanSource_Tests_` followed by a
random ID, and deletes them at the end.

## Run them

`dotnet test`, or **Run All Tests** in Visual Studio, runs them with the other tests. To run only these:

```
dotnet test --filter "FullyQualifiedName~Integration"
```

They use the SQL Server that the application uses on your machine, from `appsettings.Development.json` or your
User Secrets. Your account must be able to create databases. If the application creates its database when you run
it, the tests work too.

If they cannot connect, they are skipped and the other tests still run. The summary then shows a number after
`Skipped`. To see the reason, open the skipped test in Test Explorer, or run:

```
dotnet test --logger "console;verbosity=normal"
```

## Use another SQL Server

Set `LOANSOURCE_TEST_SQLSERVER` to a connection string. The database name in it is ignored. With this set, the
tests fail instead of being skipped when they cannot connect, so set it on a build server. Never point it at a
live server.

For example, with [Docker](https://www.docker.com) in PowerShell:

```
docker run -d --name loansource-tests -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=Local-Test-1" -p 14333:1433 mcr.microsoft.com/mssql/server:2025-latest
$env:LOANSOURCE_TEST_SQLSERVER = "Server=localhost,14333;User ID=sa;Password=Local-Test-1;Encrypt=True;TrustServerCertificate=True"
dotnet test
```

Wait about 30 seconds after the first command, because the server takes a while to start. The password is only
for this temporary server. To delete it, run `docker rm -f loansource-tests`.

## If a run is stopped halfway

Stopping the tests can leave their database behind. You can delete any database whose name starts with
`LoanSource_Tests_` in SQL Server Management Studio.

## Add a test

Put the class in the `Integration` folder with `[Collection(DatabaseCollection.Name)]`, take a `TestDatabase` in
its constructor, and use `[SqlServerFact]` instead of `[Fact]`, or `[SqlServerTheory]` instead of `[Theory]`. The
classes share one database, so give each test its own user with `AddUserAsync`. Do not use EF Core's in-memory
provider, because it does not enforce keys and relationships.
