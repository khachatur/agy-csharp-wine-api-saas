# VinoBase: a full-stack SaaS built with Google Antigravity

A modern SaaS MVP for exploring, searching, and managing wine ratings (**32,780+ wines**, **404 regions**, **8 varieties**, ratings **85–99**) — built with **C# (.NET 10)**, **Entity Framework Core**, and **SQL Server** on the backend, and lightweight static HTML/CSS/JS frontends hosted on **GitHub Pages**.

- **Live Landing Page (GitHub Pages):** https://khachatur.github.io/agy-csharp-wine-api-saas/
- **API Base URL (local):** `http://localhost:3000`

This project is designed as a hands-on workspace for practicing AI-assisted development with **Google Antigravity (`agy`)**.

---

## Architecture & Tech Stack

| Part | Where | Tech |
|---|---|---|
| API | `src/`, `openapi.yaml` | C# / ASP.NET Core Minimal API (.NET 10), EF Core, SQL Server |
| Tests | `tests/WineApi.Tests/` | 47 xUnit unit & integration tests (`WebApplicationFactory` + isolated SQLite `:memory:`) |
| Explorer Frontend | `docs/` (`main` branch) | Vanilla HTML5, CSS3, ES6+ JavaScript (no build step) |
| Landing Page | `website` branch (`/` root) | Static Bootstrap 5 SaaS landing page served by GitHub Pages |
| Container | `Dockerfile` | Multi-stage, non-root Linux container with built-in `healthcheck` subcommand |
| CI/CD | `.github/workflows/ci.yml` | Format, build, test, OpenAPI lint, Docker + SQL Server smoke test, GHCR publish |
| Smoke test | `deploy/smoke-test.sh` | Health, OpenAPI spec, `401` without key, signup, `200` with key |
| Agent setup | `AGENTS.md` | Google Antigravity rules and instructions |

---

## Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) (10.0 LTS)
- **SQL Server** (SQL Server Express, LocalDB, or Docker container)
- **EF Core CLI tool** (`dotnet tool install --global dotnet-ef`)
- **Python 3.12+** (optional, for serving `docs/` locally via `py`)
- **cloudflared** (optional, for exposing the local API over a free temporary HTTPS tunnel)
- A modern browser and Git / GitHub account (for GitHub Pages)

---

## Getting Started (Local Development)

### 1. Data Setup

Ensure the CSV dataset is located in the repository at:

```text
data/wine-ratings.csv
```

> **Note:** In `data/wine-ratings.csv`, the `grape` column is currently empty across all 32,780 rows and is returned as `null` in JSON responses.

### 2. Backend Setup

Configure your SQL Server connection string via User Secrets (never commit real passwords):

```powershell
dotnet user-secrets init --project src
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=WineApiDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src
```

Apply EF Core migrations and run the API:

```powershell
dotnet ef database update --project src
dotnet run --project src
```

The API listens on **`http://localhost:3000`**. On first run, `DbSeeder` imports all 32,780 records from `data/wine-ratings.csv` into SQL Server idempotently if the `Wines` table is empty.

### 3. Frontend Setup (Local)

Serve the `docs/` explorer folder from the repository root:

```powershell
cd C:\dev\agy-csharp-wine-api-saas
py -m http.server 8000 -d docs
```

Open `http://localhost:8000` in your browser. Update `API_BASE_URL` in `docs/assets/config.js` if your API runs on a different port or host.

---

## API Endpoints

> **Important:** Call API endpoints on **`http://localhost:3000`** (not the static frontend port `8000`). Protected endpoints require the `x-api-key` HTTP header, so opening them directly in a browser address bar without a header returns `401 Unauthorized`.

| Method | Path | API Key Required |
|---|---|---|
| `GET` | `/health` | No |
| `GET` | `/openapi.yaml` | No |
| `POST` | `/signup` | No |
| `GET` | `/wines?region=&variety=&min_rating=&max_rating=&limit=&offset=` | Yes |
| `GET` | `/wines/search?q=` | Yes |
| `GET` | `/wines/region/{region}` | Yes |
| `GET` | `/regions` | Yes |
| `GET` | `/varieties` | Yes |

Empty query parameters (such as `?limit=&offset=`) safely fall back to defaults (`limit=20`, `offset=0`).

### Authentication & Rate Limits

- Pass the API key in the `x-api-key` HTTP header.
- **Free tier:** 30 requests / minute.
- **Pro tier (mocked):** 300 requests / minute.
- Exceeding the limit returns `429 Too Many Requests` with a `Retry-After` header.
- Keys (`wk_...`) are stored strictly as **SHA-256 hashes** in SQL Server and returned only once at signup.
- CORS allows `http://localhost:8000` and HTTPS GitHub Pages origins (`https://<username>.github.io`).

```powershell
# Quick test in PowerShell
$signup = Invoke-RestMethod -Method Post -Uri "http://localhost:3000/signup" `
  -ContentType "application/json" -Body '{"email":"you@example.com"}'

$headers = @{ "x-api-key" = $signup.api_key }
Invoke-RestMethod -Uri "http://localhost:3000/wines/search?q=Bourbon" -Headers $headers
Invoke-RestMethod -Uri "http://localhost:3000/regions" -Headers $headers
Invoke-RestMethod -Uri "http://localhost:3000/varieties" -Headers $headers
```

---

## Verification & Testing

```powershell
dotnet test
dotnet format --verify-no-changes
```

### Container & Healthcheck

The `Dockerfile` builds a multi-stage, non-root Linux image with a built-in `healthcheck` subcommand (`dotnet WineApi.dll healthcheck`) used by Docker `HEALTHCHECK` without requiring `curl` or a shell.

After running the container, verify it with:

```bash
./deploy/smoke-test.sh http://localhost:3000
```

---

## GitHub Pages

The live SaaS landing page is deployed from the **`website`** branch (root `/`) to:

- **URL:** https://khachatur.github.io/agy-csharp-wine-api-saas/
- **Branch & folder:** `Settings` → `Pages` → `Deploy from a branch` → **`website`** → **`/ (root)`**
- **Contents:** standalone Bootstrap 5 landing page (`index.html` and `assets/`)
- **CORS:** `https://khachatur.github.io` (and any `https://<username>.github.io` origin) is already allowed by the API.

*(The `docs/` folder on `main` provides the full interactive wine explorer frontend and can also be deployed from `main` → `/docs` if preferred.)*

---

## Free Online Testing with Cloudflare Tunnel (No Hosting Cost)

GitHub Pages serves only static files, so to call `POST /signup` online from https://khachatur.github.io/agy-csharp-wine-api-saas/ without paid hosting, expose your local API over a free temporary HTTPS tunnel using **Cloudflare Tunnel**.

### 1. Install `cloudflared` (one-time)

```powershell
winget install --id Cloudflare.cloudflared
```

### 2. Start the local API (`http://localhost:3000`)

```powershell
cd C:\dev\agy-csharp-wine-api-saas
dotnet run --project src
```

### 3. Open the temporary HTTPS tunnel

In a second terminal:

```powershell
cloudflared tunnel --url http://localhost:3000
```

Copy the generated `https://<random-subdomain>.trycloudflare.com` URL.

### 4. Point the GitHub Pages site to the tunnel URL

Update `API_BASE_URL` in `index.html` on the **`website`** branch (and optionally `docs/assets/config.js` on `main`) to the `https://....trycloudflare.com` URL, then commit and push.

> **Limitations:** The quick tunnel URL is **temporary** — it changes every time `cloudflared` restarts and stays online only while your computer, API, and tunnel process are running.

---

## Working with Google Antigravity (`agy`)

See [`AGENTS.md`](./AGENTS.md) for the full set of architectural guidelines, coding conventions, and verification steps followed in this repository.

---

## License

MIT
