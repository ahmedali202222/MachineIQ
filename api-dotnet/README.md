# MachineIQ Jam API (C# / ASP.NET Core)

The backend for the [Jam helper](https://ahmedali202222.github.io/MachineIQ/). Without it, each phone
keeps its own jam log. With it, the whole crew shares one log in SQL Server, and the floor gets
downtime reports: which machines lose the most time, which jams keep coming back, and what usually
fixes each one.

**Stack:** C# · .NET 10 · ASP.NET Core Web API · Entity Framework Core · SQL Server / Azure SQL
(SQLite for local runs) · xUnit · OpenAPI · GitHub Actions · Azure App Service

## What it does

| Endpoint | What it's for |
| --- | --- |
| `GET /api/machines` | The 13 machines (FM-01 to FM-09, INK-01 → INS-01, INK-02 → INS-02) and the problems each can have |
| `POST /api/jams` | Log a cleared jam: machine, problem, seconds, what fixed it. The reply says if it's now a **repeat jam** |
| `GET /api/jams` | Recent jams, filtered by machine, problem and day range |
| `DELETE /api/jams/{id}` | Remove a jam logged by mistake |
| `GET /api/reports/today` | Today's jams, downtime, longest jam, per machine, and what's repeating right now |
| `GET /api/reports/summary?days=7` | Downtime by problem, machine and shift; repeat-jam days; top fix per problem |
| `GET/POST/DELETE /api/notes` | Shared crew notes on a problem, for a whole machine type or one machine |
| `GET /health` | Health check, including the database |
| `/scalar` | Interactive API docs (OpenAPI at `/openapi/v1.json`) |

**Floor rules the API enforces**

- **Repeat jam:** the same jam on the same machine 3 times in one floor day (setting `Floor:RepeatJamThreshold`).
  "Something broke" is a maintenance call, so it never counts.
- **Problems must fit the machine:** no "Nozzle clog" on a FlowMaster, no "Front table jam" on an inkjet.
- **Floor time, not server time:** days and shifts use the floor's time zone (`America/Detroit`), so a jam
  at 9:30 pm counts for today, not tomorrow (UTC). Shifts default to 6 am–2 pm and 2 pm–10 pm and
  are set in `appsettings.json`.
- **Offline sync:** a phone can send jams it saved without signal, up to 7 days late, never in the future.

## How it's built

```
Controllers/   HTTP endpoints, request validation (data annotations), status codes
Services/      Business rules: JamService (logging + repeat rule), ReportService, NoteService,
               FloorClock (time zone + shifts), FloorRuleExceptionHandler (rule errors → 400)
Data/          EF Core DbContext, IJamRepository / JamRepository
Domain/        Machine, JamEvent, FloorNote, ProblemCatalog
Contracts/     Request/response DTOs, kept separate from the database entities
sql/           Hand-written T-SQL downtime queries (GROUP BY, HAVING, window functions)
```

- `JamService` depends on the `IJamRepository` interface, so its rules are unit tested with an
  in-memory fake. No database needed.
- `FloorClock` takes .NET's `TimeProvider`, so tests can pin "now" and check shifts across daylight saving.
- Reports group and count **in the database**: EF Core turns the LINQ into `GROUP BY ... HAVING`.
- The same code runs on SQL Server and SQLite. You pick with `Database:Provider`.

## Run it

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
cd api-dotnet
dotnet run --project src/MachineIQ.Api
# open http://localhost:5070/scalar
```

That uses a local SQLite file (`machineiq.db`), created on first run. `MachineIQ.Api.http` has ready-made
requests for VS Code, Visual Studio or Rider.

To run against SQL Server locally instead:

```bash
docker run -d --name mssql -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=Local!Passw0rd" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest

Database__Provider=SqlServer \
ConnectionStrings__MachineIq="Server=localhost,1433;Database=MachineIQ;User Id=sa;Password=Local!Passw0rd;TrustServerCertificate=True" \
dotnet run --project src/MachineIQ.Api
```

## Tests

```bash
dotnet test
```

46 tests:
- **Unit:** repeat-jam rule, machine/problem validation, offline-sync limits, shifts and floor days through daylight saving.
- **Integration:** start the real API in memory (`WebApplicationFactory`) on a fresh database and call it over HTTP.

CI runs the full suite twice on every pull request: once on SQLite and once on a real SQL Server 2022
container. To run the SQL Server version yourself, set
`MIQ_TEST_SQLSERVER="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True"`.

## Deploy to Azure

Both pieces have free tiers.

1. **Azure SQL:** in the Azure portal, create an *Azure SQL Database* (use the free offer). Under
   *Networking*, allow Azure services to connect. Copy the ADO.NET connection string.
2. **App Service:** create a *Web App* with Runtime **.NET 10**, OS **Linux**, plan **Free F1**.
3. In the Web App → *Settings → Environment variables*, add:
   - `Database__Provider` = `SqlServer`
   - `ConnectionStrings__MachineIq` = the connection string from step 1, with your password filled in
4. In the Web App → *Overview*, click **Download publish profile**.
5. In GitHub → repo *Settings → Secrets and variables → Actions*:
   - secret `AZURE_WEBAPP_PUBLISH_PROFILE` = the publish profile file contents
   - variable `AZURE_WEBAPP_NAME` = the Web App name
6. *Actions → Deploy Jam API to Azure → Run workflow*. When it finishes, open
   `https://<app-name>.azurewebsites.net/health`.
7. **Connect the Jam helper:** add a repository variable `JAM_API_URL` = `https://<app-name>.azurewebsites.net`,
   then re-run *Deploy Jam helper*. Every "Fixed it" now goes to the shared log, and the phone still
   keeps its own copy for when there's no signal.

The tables and the 13 machines are created on first start. If a different site uses this API, change the
machine list in `Domain/ProblemCatalog.cs` and the CORS origins in `appsettings.json`.
