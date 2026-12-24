# CleanApiKit

Minimal, production-grade **C# / .NET 8 Web API** starter kit with typed `Result<T>` error handling, RFC 7807 `ProblemDetails`, structured logging, SQL migrations, and real integration tests.

Built by [Zeshan Mehmood](https://zeshanmehmood.com) — sharp defaults, no enterprise bloat.

## Design philosophy

Most .NET starters drown you in ceremony: MediatR pipelines for every use case, repository wrappers over EF Core, and three layers that mostly pass DTOs around.

CleanApiKit takes the opposite approach:

- **Vertical slices** for features (`Features/Projects/`) instead of horizontal layer soup
- **Typed `Result<T>`** for expected business outcomes — no exception-driven control flow for validation, 404s, or conflicts
- **Explicit SQL** (Dapper + `DbConnection`) you can read, tune, and port to PostgreSQL or SQL Server
- **Ordered `.sql` migrations** tracked in `_schema_migrations`, applied idempotently on startup
- **RFC 7807 responses** mapped directly from `Result` / `Result<T>` — plus a global handler for unexpected failures

## Project structure

```text
CleanApiKit.sln
Directory.Build.props
src/CleanApiKit.Api/
  Common/Results/          # Error, Result, Result<T>, ToHttpResult
  Common/Exceptions/       # GlobalExceptionHandler (safe 500 ProblemDetails)
  Infrastructure/Data/     # Connection factory + SQL migration runner
  Infrastructure/Logging/  # X-Correlation-ID + request timing
  Features/Projects/       # Example CRUD vertical slice
tests/CleanApiKit.IntegrationTests/
```

## `Result<T>` → `ProblemDetails` flow

1. Handlers return `Result.Success(value)` or `Result.Failure(Error.…)`
2. Endpoints call `result.ToHttpResult(httpContext)`
3. Mapping:
   - `Validation` → `400` `HttpValidationProblemDetails`
   - `NotFound` → `404` `ProblemDetails`
   - `Conflict` → `409` `ProblemDetails`
   - `Unauthorized` → `401` `ProblemDetails`
   - unexpected exceptions → `500` via `IExceptionHandler` (no internal leak)

Every problem payload includes `traceId` for correlation with structured logs.

## SQL migrations

Embedded scripts under `Infrastructure/Data/Migrations/` (e.g. `001_CreateProjectsTable.sql`) are discovered, ordered by filename, and applied once. Re-running the runner is a no-op for already-recorded ids in `_schema_migrations`.

## API surface

| Method | Path | Notes |
|--------|------|--------|
| `GET` | `/health` | Liveness |
| `GET` | `/api/projects` | List |
| `GET` | `/api/projects/{id}` | Get |
| `POST` | `/api/projects` | Create (`201`) |
| `PATCH` | `/api/projects/{id}` | Partial update |
| `DELETE` | `/api/projects/{id}` | Delete (`204`) |

## Local commands

```bash
dotnet restore
dotnet build
dotnet run --project src/CleanApiKit.Api
dotnet test
```

Default connection string (SQLite file) lives in `appsettings.json`. Override with `ConnectionStrings__Default`.

## Author

**Zeshan Mehmood** — [zeshanmehmood.com](https://zeshanmehmood.com) · [hello@zeshanmehmood.com](mailto:hello@zeshanmehmood.com)

MIT licensed. Keep the attribution; ship something useful.
