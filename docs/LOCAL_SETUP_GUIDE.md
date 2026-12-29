# ForensIQ — Local Setup Guide (Windows / PowerShell)

This guide takes you from a fresh clone to a running ForensIQ stack: ASP.NET Core API + SQL Server + React/Vite frontend, with demo data seeded. Every command is PowerShell, run from the repository root unless a different directory is stated.

> **Security note:** this guide contains only placeholders and the documented *development-only* demo password (`ForensIQ!Demo2026`). Never commit real connection strings, passwords, or JWT keys to git. Real secrets belong in .NET User Secrets or environment variables.

---

## 1. Required software

| Tool | Version | How to check | Get it |
|---|---|---|---|
| .NET SDK | 8.0.100+ targeting `net8.0` (`global.json` pins `8.0.100`, `rollForward: latestMajor` — SDK 9/10 also works) | `dotnet --version` | https://dotnet.microsoft.com/download |
| Node.js | 20+ (developed on Node 22/26; Vite 8 requires Node 20.19+ or 22.12+) | `node --version` | https://nodejs.org |
| SQL Server | 2022 — any of: full instance, **LocalDB** (ships with Visual Studio / SQL Server Express), or Docker | see §2 | https://learn.microsoft.com/sql/sql-server |
| `dotnet-ef` global tool | 8.x (EF Core tools matching the EF Core 8 packages) | `dotnet ef --version` | `dotnet tool install --global dotnet-ef --version 8.*` |
| Git | any recent | `git --version` | https://git-scm.com |

Optional but useful:

- **SQL Server Management Studio (SSMS)** or **Azure Data Studio** — browse the database.
- **`sqlcmd`** — command-line SQL client (installed with SQL Server / ODBC tools).

---

## 2. SQL Server and the database

Pick **one** of the following.

### Option A — LocalDB (simplest, no password)

LocalDB is a lightweight SQL Server that comes with Visual Studio or the SQL Server Express LocalDB installer. It is already present on most dev machines.

```powershell
# Verify it exists (prints the instance name if installed)
sqllocaldb info

# Start the default instance if it is stopped
sqllocaldb start MSSQLLocalDB
```

Connection string for LocalDB (Windows auth, no password):

```
Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True
```

### Option B — Full SQL Server instance

Install SQL Server 2022 (Developer edition is free) or use Docker:

```powershell
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=<your-strong-password>" `
  -p 1433:1433 --name forensiq-sql -d mcr.microsoft.com/mssql/server:2022-latest
```

Connection string (SQL login):

```
Server=localhost,1433;Database=ForensIQ;User Id=sa;Password=<your-strong-password>;Encrypt=True;TrustServerCertificate=True
```

> `TrustServerCertificate=True` is acceptable for **local development only**.

The database itself is created by the migration step (§4) or the idempotent schema script (§4b) — you do not need to create it manually.

---

## 3. Backend configuration (connection string + secrets)

The API reads `ConnectionStrings:DefaultConnection` and `Jwt:SigningKey`. For local development the recommended mechanism is **.NET User Secrets** (already wired via `Microsoft.UserSecrets` in Development).

From the **repository root**:

```powershell
# LocalDB example — adjust Database= and Server= for your instance
dotnet user-secrets --project src/ForensIQ.Api set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True"

# JWT signing key — must be at least 32 bytes. Generate one:
$bytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)
dotnet user-secrets --project src/ForensIQ.Api set "Jwt:SigningKey" $key
```

Check what is configured (values are shown — do not paste them anywhere public):

```powershell
dotnet user-secrets --project src/ForensIQ.Api list
```

Other useful overrides (environment variables, double underscore):

| Setting | Env var | Default (Development) |
|---|---|---|
| Browser origins for CORS | `Cors__AllowedOrigins` | `http://localhost:5173` |
| Evidence file storage root | `Storage__RootPath` | `App_Data/evidence` under the API folder |
| Dev mail drop (verification/reset tokens) | `Email__DropPath` | `App_Data/mail` |
| Integration mode (Volatility/AI) | `Integrations__Volatility__Mode`, `Integrations__Ai__Mode` | `Mock` |

`appsettings.Development.json` already supplies CORS for `http://localhost:5173`, the storage root, JWT issuer/audience, and logging. You normally only need the two secrets above.

---

## 4. Create the database schema

The API **never** runs migrations or seeds data at startup — this is deliberate.

### 4a. EF Core migrations (recommended)

```powershell
# One-time: install the EF tools if missing
dotnet tool install --global dotnet-ef --version 8.*

# Build the Infrastructure project once (migrations live there)
dotnet build src/ForensIQ.Infrastructure/ForensIQ.Infrastructure.csproj

# Apply all migrations — creates the database if it does not exist
dotnet ef database update --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure
```

This creates 33 application tables plus `__EFMigrationsHistory`, foreign keys, check constraints and the append-only triggers (see `docs/DATABASE.md`).

### 4b. Alternative — idempotent SQL script

`database/forensiq-schema.sql` is a generated, re-runnable deployment script:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -I -d ForensIQ_Dev -i database/forensiq-schema.sql -b
```

(`-I` = quoted identifiers ON — required by the filtered indexes. `-E` = Windows auth; for SQL login use `-U sa -P <password>`.)

### 4c. Seed demo data (optional but recommended for demos)

```powershell
$env:Storage__RootPath = "$PWD\storage"
dotnet run --project src/ForensIQ.Seeder -- --migrate
```

- `--migrate` applies pending migrations first (you can skip it if you already ran §4a).
- The seeder is **idempotent** (safe to re-run) and **refuses to run in Production** unless `--allow-production` is passed.
- It creates fake cases, evidence metadata, analysis runs, findings, notifications and timeline events covering every UI state, plus the demo accounts in §7. It never stores a real memory image.

---

## 5. Build and run the API

From the **repository root**:

```powershell
dotnet restore ForensIQ.sln
dotnet build ForensIQ.sln
dotnet run --project src/ForensIQ.Api
```

The API listens on **http://localhost:5000** (the `http` profile in `Properties/launchSettings.json`; `dotnet run` uses it automatically and opens Swagger).

Endpoints:

| URL | Purpose |
|---|---|
| http://localhost:5000/swagger | Swagger UI (Development only) |
| http://localhost:5000/health/live | Liveness — no database check |
| http://localhost:5000/health/ready | Readiness — **checks SQL Server connectivity** |
| http://localhost:5000/api/v1/system/info | Authenticated diagnostic probe (401 without a token = working) |

Leave this terminal running. In a **second** terminal, continue with §6.

---

## 6. Frontend (React + Vite)

From the **`web/` directory**:

```powershell
cd web
npm ci          # clean install from package-lock.json (or: npm install)
npm run dev     # Vite dev server
```

Open **http://localhost:5173**.

The Vite dev server proxies `/api/*` and `/health/*` to `http://localhost:5000` (`web/vite.config.ts`), so the browser sees one origin — required because the auth cookies are `SameSite=Strict`. `server.host: true` makes it reachable on both `localhost` and `127.0.0.1`.

Other frontend commands (still in `web/`):

```powershell
npm run build    # type-check (tsc) + production build -> dist/
npm run lint     # oxlint
npm test         # vitest unit tests
npx playwright test   # E2E (needs dev server + API running; see web/e2e/)
```

---

## 7. Verify everything is connected

With the API running:

```powershell
# 1. Liveness
curl http://localhost:5000/health/live

# 2. Readiness — must report database: Healthy
curl http://localhost:5000/health/ready
# expected: {"status":"Healthy", ..., "checks":[{"name":"database","status":"Healthy", ...}]}

# 3. Through the Vite proxy (frontend origin)
curl http://localhost:5173/health/ready

# 4. Real login (seeded demo account)
curl -X POST http://localhost:5000/api/v1/auth/login `
  -H "Content-Type: application/json" `
  -d '{"email":"supervisor@forensiq.local","password":"ForensIQ!Demo2026"}'
# expected: HTTP 200 + accessToken + Set-Cookie headers
```

In the browser: sign in at http://localhost:5173/login — the Dashboard should show populated case/evidence/run data if you seeded (§4c).

---

## 8. Stopping everything

- **API:** `Ctrl+C` in the API terminal.
- **Frontend:** `Ctrl+C` in the Vite terminal.
- **SQL Server (Docker only):** `docker stop forensiq-sql`.
- **LocalDB:** `sqllocaldb stop MSSQLLocalDB` (optional — it auto-stops).

---

## 9. Demo / test accounts

Created by the seeder (§4c). **Development only — fake data, local passwords.**

| Email | Password | Workspace role | Verified | Notes |
|---|---|---|---|---|
| `supervisor@forensiq.local` | `ForensIQ!Demo2026` | Supervisor (own ws + "ForensIQ Demo Lab") | Yes | Full access to all seeded cases |
| `investigator@forensiq.local` | `ForensIQ!Demo2026` | Investigator in "ForensIQ Demo Lab" (Supervisor of own ws) | Yes | Assigned to seeded cases |
| `analyst@forensiq.local` | `ForensIQ!Demo2026` | Investigator in "ForensIQ Demo Lab" | Yes | Same access pattern as investigator |

Register your own account at http://localhost:5173/register — verification/reset tokens are written to the dev mail drop at `src/ForensIQ.Api/App_Data/mail/<date>/*.txt` (or returned in the API response in Development).

---

## 10. Common problems

| Symptom | Cause | Fix |
|---|---|---|
| `localhost:5173` shows **502 Bad Gateway** on login/register | API is not running | Start it: `dotnet run --project src/ForensIQ.Api` (§5) |
| `/health/ready` → `database: Unhealthy` | Wrong connection string, SQL Server stopped, or DB missing | Check `dotnet user-secrets list`; `sqllocaldb start MSSQLLocalDB`; re-run migrations (§4) |
| API exits immediately: "Jwt:SigningKey … required" / connection string error | Missing user secrets | §3 — both secrets are mandatory |
| `dotnet ef` → "Could not execute because the specified command…" | EF tools not installed | `dotnet tool install --global dotnet-ef --version 8.*` |
| Login → **429 Too Many Requests** | Auth rate limit (10/min per IP) | Wait 60 s; limits in `RateLimiting` config |
| Login → 401 "email or password incorrect… or not verified" | Wrong password **or unverified email** | Register → verify via mail drop token; seeded accounts are pre-verified |
| CORS errors in browser console | Frontend origin not allowed | `Cors__AllowedOrigins` must include `http://localhost:5173` (already in `appsettings.Development.json`) |
| `localhost` works but `127.0.0.1:5173` refused (or vice versa) | Old Vite binding | `server.host: true` is set in `vite.config.ts`; restart `npm run dev` |
| Build error CS8xxx / analyzer error | Source compile issue | `dotnet build ForensIQ.sln` shows the file/line; warnings are errors by design |
| Port 5000/5173 already in use | Another instance running | `netstat -ano | findstr :5000` → `taskkill /PID <pid> /F`, or pick another port and update the Vite proxy target |
| Seed fails: "Cannot reach the database" | DB doesn't exist yet | Pass `--migrate` or run §4a first |
| Seed refuses to run | `ASPNETCORE_ENVIRONMENT=Production` | Intended safety; use Development or `--allow-production` |

---

## Quick reference — fresh start in 6 commands

```powershell
# Terminal 1 — API (repo root)
dotnet restore ForensIQ.sln
dotnet run --project src/ForensIQ.Api

# Terminal 2 — database schema + demo data (repo root, once)
dotnet build src/ForensIQ.Infrastructure/ForensIQ.Infrastructure.csproj
dotnet ef database update --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure
$env:Storage__RootPath = "$PWD\storage"
dotnet run --project src/ForensIQ.Seeder -- --migrate

# Terminal 3 — frontend (repo root)
cd web; npm ci; npm run dev
```

Then open **http://localhost:5173** and sign in with a §9 account.
