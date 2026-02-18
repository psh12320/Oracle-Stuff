# Report Configuration Explorer (VB.NET + Oracle)

This project runs a small ASP.NET Core web app in VB.NET that:

- Reads report configurations from Oracle table `"Report Configuration Table"`.
- Groups data by **Menu Number** into visual columns (`M1`, `M2`, `M3`, ...).
- Shows each **Report Name** under its menu column.
- Executes the selected report SQL and displays query output rows in a result panel.
- Displays the selected record details:
  - Menu Number
  - Report Code
  - Report Name
  - Executed Query (formatted SQL)

## Oracle setup

Edit `/Users/shricharan/projects/OracleStuff/ReportExplorer/appsettings.json`:

- `Oracle.ConnectionString`: your Oracle connection string.
- `Oracle.ProviderFactoryType`: provider factory type (default: `Oracle.ManagedDataAccess.Client.OracleClientFactory, Oracle.ManagedDataAccess`).
- `Oracle.TableSchema`: optional schema name.
- `Oracle.TableName`: table name (default is `Report Configuration Table`).
- `Oracle.UseSampleDataWhenUnavailable`: when `true`, returns demo data if Oracle access fails.
- `Oracle.MaxResultRows`: cap on rows returned per execution.
- `Oracle.QueryTimeoutSeconds`: SQL execution timeout.
- `Oracle.Columns.*`: exact Oracle column names (default values match the names you provided).

For Oracle provider support, make sure Oracle Managed Data Access is available to the app (for example by adding:

```bash
dotnet add package Oracle.ManagedDataAccess.Core
```

).

If `ConnectionString` is empty, the app serves sample data so UI can still be tested.

## Run locally (with .NET 8)

```bash
dotnet restore
dotnet run
```

Open:

- `http://localhost:5000` or the URL printed by `dotnet run`.
