# Database tables

The tables are created by [EF Core migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/).
A migration is a C# file, generated from the entities, that changes the database from one version to the
next. The migrations are in `src/LoanSource.Infrastructure/Persistence/Migrations`.

`InitialCreate` creates the ASP.NET Core Identity tables, whose names start with `AspNet`, and
`BorrowerProfiles` and `InvestorProfiles`. `AddCustomerNames` adds the first and last name to both
profile tables, empty for the customers that are already there. The lending tables are added with the features that
need them.

Do not run `LoanSource_SQL_Server_Schema.sql` against this database. It is the design to follow when adding
tables, and it fails because it creates the profile tables again.

## Create or update the database on your machine

You need SQL Server running on your machine and a Windows account that can create databases. If your SQL
Server is a named instance such as `SQLEXPRESS`, or uses a SQL Server login, first set your own connection
string in User Secrets. See [Database connection](Configuration.md#database-connection).

Then run the application. In the `Development` environment, which Visual Studio uses, it creates the
`LoanSource` database if it does not exist and applies the migrations that it does not have yet. Your data is
kept between runs. A new migration only makes the changes written in it. The application then adds any
[roles](Identity.md#roles) that are missing.

If the update fails, the application logs `The database could not be created or updated`, with the reason,
and starts anyway. Without a SQL Server, it can take about 15 seconds longer to start. To turn the update
off on your machine, run:

```
dotnet user-secrets set "Database:UpdateOnStartup" "false" --project src/LoanSource.Web
```

### From the command line

You can also update the database without running the application. Run these from the folder that contains
`LoanSource.sln`:

```
dotnet tool restore
dotnet ef database update --project src/LoanSource.Infrastructure --startup-project src/LoanSource.Web
```

The first command installs the version of the `dotnet ef` tool that this repository uses. The second makes the
same table changes as the application, and ends with `Done.` You can run it again safely. It does not add the
roles. The application adds them the next time it starts.

## On a live site

The application never updates the database outside `Development`, even if `Database:UpdateOnStartup` is turned
on there. The check is in `Program.cs`. Before going live, decide how migrations are applied and the roles are
added as a step of the deployment, and make sure `ASPNETCORE_ENVIRONMENT` is not `Development` on the server.

## Check the result

In SQL Server Management Studio or Visual Studio's SQL Server Object Explorer, connect to your server and
open **Databases > LoanSource > Tables**. There should be ten tables: seven `AspNet` tables, the two profile
tables, and `__EFMigrationsHistory`, where EF Core records what it has applied. `AspNetRoles` should have
three rows: `Borrower`, `Investor` and `Admin`.

## If it fails

| Message | What to do |
| --- | --- |
| `The server was not found or was not accessible` | Check in Windows Services that SQL Server is running. If it is listed as `SQL Server (SQLEXPRESS)`, set the named instance in User Secrets |
| `Login failed for user` | Your Windows account has no access to that SQL Server. Use the account that installed it, or ask its administrator |
| `CREATE DATABASE permission denied` | Your account can sign in but cannot create databases. It needs the `dbcreator` role |
| `There is already an object named` | The database already has tables that the migrations did not create. Use an empty database |

## Start again with an empty database

This deletes the database that your connection string points to, with everything in it. It asks first.

```
dotnet ef database drop --project src/LoanSource.Infrastructure --startup-project src/LoanSource.Web
```

Then run the application, or `dotnet ef database update`, to create it again.

## Change the tables

1. Change the entity in `src/LoanSource.Domain`, or its mapping in
   `src/LoanSource.Infrastructure/Persistence/Configurations`.
2. Generate a migration, with a name that describes the change:

   ```
   dotnet ef migrations add AddLoanRequests --project src/LoanSource.Infrastructure --startup-project src/LoanSource.Web --output-dir Persistence/Migrations
   ```

3. Read the generated file. Look for dropped columns, because they lose data.
4. Run the application to update your database, run the tests, and commit all the files in `Migrations`.

Do not edit or delete a migration that is already in `main`, because other databases may have applied it.
Add another one instead. `MigrationTests` fails if an entity changes without a migration.
