# VinoBase: a full-stack SaaS built with Google Antigravity 🍷

A modern SaaS MVP for exploring, searching, and managing wine ratings (32,780+ wines) — built with **C# (.NET)**, **Entity Framework Core**, and **SQL Server** on the backend, and a lightweight **Static HTML, CSS, and JavaScript** frontend designed for **GitHub Pages**.

This project is designed as a hands-on workspace for practicing AI-assisted development with **Google Antigravity (`agy`)**.

---

## 🏗️ Architecture & Tech Stack

| Part | Where | Tech |
|---|---|---|
| API | `src/`, `openapi.yaml` | C# / ASP.NET Core Minimal API, EF Core, SQL Server |
| Tests | `tests/WineApi.Tests/` | End-to-end integration tests through the real router |
| Frontend | `docs/` | Vanilla HTML5, CSS3, ES6+ JavaScript (GitHub Pages) |
| Container | `Dockerfile` | Multi-stage, non-root Linux container |
| CI/CD | `.github/workflows/` | Format, build, test, OpenAPI lint, smoke test, GHCR publish |
| Smoke test | `deploy/smoke-test.sh` | Health, 401 without key, signup, 200 with key |
| Agent setup | `AGENTS.md`, `.agents/` | Google Antigravity rules and instructions |

---

## 📋 Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) (8.0 or 9.0)
- **SQL Server** (SQL Server Express, LocalDB, or Docker container)
- **EF Core CLI tool** (`dotnet tool install --global dotnet-ef`)
- **Python 3.12+** (optional, for serving `docs/` locally via `py`)
- A modern browser and Git / GitHub account (for GitHub Pages)

---

## 🚀 Getting Started (Local Development)

### 1. Data Setup

Ensure your CSV dataset is located in the repository at:

```text
data/wine-ratings.csv
```

*(On your local machine, this corresponds to `C:\dev\agy-csharp-wine-api-saas\data\wine-ratings.csv`.)*

### 2. Backend Setup

Configure your SQL Server connection string via User Secrets (never commit real passwords):

```powershell
dotnet user-secrets init --project src
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\mssqllocaldb;Database=WineApiDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src
```

Apply EF Core migrations and run the API:

```powershell
dotnet ef database update --project src
dotnet run --project src
```

API listens on `http://localhost:3000`. On first run, `DbSeeder` imports records from `data/wine-ratings.csv` into SQL Server if the database is empty.

### 3. Frontend Setup (Local)

Serve the `docs/` folder using Python:

```powershell
py -m http.server 8000 -d docs
```

Open `http://localhost:8000` in your browser. Update `API_BASE_URL` in `docs/assets/config.js` if your API runs on a different port or host.

---

## 🔌 API Endpoints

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

### Authentication & Rate Limits
- Pass the API key in the `x-api-key` HTTP header.
- **Free tier:** 30 requests / minute.
- **Pro tier (mocked):** 300 requests / minute.
- Keys (`wk_...`) are stored strictly as **SHA-256 hashes** in SQL Server and displayed only once at signup.

```powershell
# Quick test in PowerShell
Invoke-RestMethod -Method Post -Uri "http://localhost:3000/signup" `
  -ContentType "application/json" -Body '{"email":"you@example.com"}'
```

---

## ✅ Verification & Testing

```powershell
dotnet test
dotnet format --verify-no-changes
```

---

## 🌐 Deploying the Frontend to GitHub Pages

1. Push your repository to GitHub.
2. Go to **Settings → Pages**.
3. Under **Build and deployment**, set **Source** to **Deploy from a branch**.
4. Select your main branch (`main`) and the **`/docs`** folder.
5. Click **Save**. Your frontend will be live at:
   `https://<your-username>.github.io/agy-csharp-wine-api-saas/`
6. Add this GitHub Pages URL to the API's **CORS** allowed origins.

---

## 🤖 Working with Google Antigravity (`agy`)

See [`AGENTS.md`](./AGENTS.md) for the full set of architectural guidelines, coding conventions, and verification steps followed in this repository.

---

## 📝 License

MIT