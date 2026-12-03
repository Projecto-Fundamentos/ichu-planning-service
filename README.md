# ICHU Planning Service

Standalone ASP.NET Core 10 microservice extracted from the Planning bounded context of [ICHU](https://github.com/five-smart-farm-creators/ichu-web-service), commit `b077e9f11ed9b2b8ed72f99f4e4b469a560bd062` on 2026-12-03. The intended destination is the Projecto-Fundamentos organization, maintained by AlexanderAliaga19 (UPC).

## Scope

The service exposes all 16 existing Planning operations: campaign creation and listing; scheduled activities; applications; follow-ups; calendar and reminders; nutrition plans and current ration; withdrawal periods. Public routes, JSON fields, enum values and business errors are retained. See `openapi.json` and `CONTRACT.md`.

Only Planning entities live in its PostgreSQL database. IAM, Cattle Information and Operations Monitoring are accessed over authenticated HTTP ports. No other bounded context implementation, database table or seeder is included. The namespaces retain their upstream names to limit extraction changes. The original monolith and report are untouched.

## Run locally

Install .NET 10 and PostgreSQL. Use a NEW dedicated database. Do not use the monolith database.

```powershell
$env:ConnectionStrings__Planning = 'Host=localhost;Database=ichu_planning;Username=planning;Password=<local-password>'
dotnet run --project FiveSmartFarmCreators.Ichu.Platform --urls http://127.0.0.1:5085
```

Startup applies the checked-in Planning migrations. `/health` verifies PostgreSQL connectivity; `/health/live` verifies the process. Swagger is at `/swagger/index.html`, the versioned contract at `/openapi/contract.json`, and generated host metadata at `/openapi/v1.json`.

The original verified IAM token is required on all business endpoints. Obtain it through the existing application login, then use Swagger Authorize or `Authorization: Bearer <token>`. A valid token without the needed ranch grant is insufficient. This service does not create accounts, manufacture tokens or bypass permissions.

Dependencies default to `https://ichu-web-service.onrender.com/`. Override `Services__Iam__BaseUrl`, `Services__Cattle__BaseUrl`, and `Services__Monitoring__BaseUrl` with the team's extracted-service HTTPS origins when ready. Only HTTPS origins and loopback HTTP for tests are accepted; redirects are disabled. Configure `Cors__Origins__0` (and subsequent indices) with the actual frontend origins when needed.

## Containers

Set `PLANNING_DB_PASSWORD` locally, then run `docker compose up --build`. PostgreSQL uses a named volume and is not exposed on a host port. The application binds `127.0.0.1:5085`. Do not commit a password or `.env` file.

The Dockerfile restores and publishes .NET 10, runs as the non-root `app` user, and listens on port 8080. Container execution requires Docker; the current validation used a Release .NET process and PostgreSQL directly.

## Deploy to Render

1. Publish this repository as `Projecto-Fundamentos/ichu-planning-service` using the UPC account.
2. Sign in to Render and choose New > Blueprint, selecting that repository and `main`.
3. Review `render.yaml`: one Free Docker web service and one separate Free PostgreSQL instance, with the private `DATABASE_URL` supplied by Render. No source credentials are needed for the public upstream API.
4. Deploy, wait for `/health` to return 200, open the assigned HTTPS Swagger URL, and execute all business operations using a real authorized team token and valid ranch, cattle and lot identifiers.
5. Configure the frontend to send Planning routes to the new URL. The old monolith may continue serving IAM, Cattle and Monitoring until their owners deploy replacements.

Render's Free PostgreSQL expires after 30 days and permits one Free PostgreSQL instance per workspace; Free web services sleep when idle. Review available resources and the selected plan before deployment. This package does not claim a completed public deployment or a reserved hostname. Official references: https://render.com/docs/blueprint-spec and https://render.com/docs/free .

## Verify

```powershell
$env:PLANNING_TEST_POSTGRES = '<connection string for an isolated test database>'
dotnet test tests/FiveSmartFarmCreators.Ichu.Platform.Tests
```

The recorded run passed 104 tests: 97 retained domain/application/transform tests and 7 standalone HTTP/PostgreSQL tests. The latter exercise all 16 business operations, the 16 unauthenticated routes, grants, invalid inputs, IAM failure/rejection, paginated herd lookup, and persistence after recreating the host. Upstream HTTP responses are controlled test doubles; the Planning host, migrations and database are real. Without the explicit test database variable, the seven database tests are marked skipped. Remote-adapter tests replace the three original in-process-facade adapter tests, which no longer apply to an extracted service.

Do not interpret local tests as proof of public HTTPS availability or successful authorization against the team's real IAM. A real end-to-end deployed check needs the hosting session and a valid team account. Existing unpaginated collection contracts and non-idempotent POST semantics remain; no new guarantees are claimed.

## Source attribution

The Planning model, controllers, application services, EF mappings, resources and original tests were authored in the upstream ICHU project. The extraction adds a dedicated host, Planning-only migrations, authenticated HTTP adapters, standalone validation and deployment configuration. Attribution and original namespaces are retained. No license grant beyond the source repository is asserted.
