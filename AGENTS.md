# VinoBase Wine API: Instructions for Antigravity Agents

A production-ready SaaS MVP: a modern C# / .NET HTTP API over 32,780+ wine ratings, backed by Entity Framework Core and SQL Server, plus a static frontend hosted on GitHub Pages.

## Repository Layout

- `src/`: The API project (.NET / C#, EF Core, SQL Server).
  - `Program.cs`: App bootstrap, DI, middleware, and minimal API route mapping.
  - `Endpoints/`: Route handlers grouped by resource (`/health`, `/signup`, `/wines`, `/regions`, `/varieties`).
  - `Auth/`: API key generation (`wk_...`), SHA-256 hashing, and rate-limiting policies.
  - `Data/`: `WineDbContext.cs`, EF Core migrations, and startup CSV importer (`DbSeeder.cs`).
- `tests/`: End-to-end integration tests (`tests/WineApi.Tests/`) using `WebApplicationFactory` against the real router and an isolated test database.
- `openapi.yaml`: The API contract. Single source of truth for every endpoint, schema, and error response.
- `docs/`: Static HTML, CSS, and JavaScript frontend served by GitHub Pages. No build step and no frontend frameworks.
  - `docs/assets/config.js`: Configurable API base URL (defaults to `http://localhost:3000`).
- `data/wine-ratings.csv`: Source dataset (32,780 wines), imported into SQL Server on first startup if the database is empty.
- `deploy/smoke-test.sh`: End-to-end verification script against a running API (health check, 401 without key, signup, 200 with key).
- `Dockerfile`: Multi-stage build producing a minimal, non-root container image.

## Commands

- **Run locally:** `dotnet run --project src` (listens on `http://localhost:3000`)
- **Run tests:** `dotnet test`
- **Format check:** `dotnet format --verify-no-changes`
- **Frontend locally:** `py -m http.server 8000 -d docs` (or `npx serve docs`)
- **Container smoke test:** `./deploy/smoke-test.sh http://localhost:3000` (after building/running the container)

## Agent Rules

Follow every file in `.agents/rules/` (if present). In short:

1. **Test Integrity:** All tests must pass. Never delete, skip, ignore, or weaken a test to make the build pass.
2. **Contract Synchronization:** Every endpoint change MUST update `openapi.yaml` and the corresponding tests in `tests/WineApi.Tests/` within the same change.
3. **Security & Secrets:** Never commit connection strings with real passwords, secrets, or API keys. API keys (`wk_...`) must be stored strictly as SHA-256 hashes and returned to the user only once at signup.
4. **CSV & Data Path:** Do not hardcode machine-specific paths like `C:\dev\...` in application code; resolve `data/wine-ratings.csv` relative to the project/app root or via configuration (`appsettings.json` / environment variables).
5. **MVP Discipline:** Keep the scope minimal. Billing is mocked. Do not add unrequested frameworks, message brokers, caching layers, or extra abstractions.
6. **EF Core & SQL Server:** Use parameterized queries / LINQ via EF Core. Ensure startup seeding is idempotent so restarting the API does not duplicate rows.