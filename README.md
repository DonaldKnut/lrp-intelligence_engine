# LRP Revenue Intelligence — ASP.NET Core API

Feature-parity port of the NestJS backend for bank-friendly .NET stacks. Public contract matches [`docs/API_CONTRACT.md`](../docs/API_CONTRACT.md) under `/api/v1`.

## Solution layout

| Project | Role |
| --- | --- |
| `Lrp.Api` | HTTP API, Swagger, rate limits, exception envelope |
| `Lrp.Application` | Use cases, ports, metric catalog |
| `Lrp.Domain` | Entities + enums (SQL column names aligned with Nest) |
| `Lrp.Infrastructure` | EF Core, JWT, BCrypt, Hangfire, stub providers |
| `Lrp.Worker` | Hangfire worker host (`Queue:Enabled=true`) |

## Prerequisites

- .NET SDK 8+
- **Microsoft SQL Server** (Express / Developer / full — same engine banks use)
- Optional: Redis only if you later swap Hangfire storage; Hangfire uses SQL Server here

## Run locally (SQL Server Express)

This machine is configured for `localhost\SQLEXPRESS` with Windows auth (`IntegratedSecurity: true`).

```powershell
# Admin once: start the engine
# Right-click PowerShell → Run as administrator, then:
.\scripts\start-sql-express.ps1

cd aspnet
dotnet restore
dotnet ef database update --project src/Lrp.Infrastructure --startup-project src/Lrp.Api
dotnet run --project src/Lrp.Api
```

For a company/default instance on port 1433, set in `appsettings.json`:

```json
"Database": {
  "Host": "YOUR_SERVER",
  "Port": 1433,
  "IntegratedSecurity": false,
  "Username": "lrp_app",
  "Password": "...",
  "Database": "lrp_revenue"
}
```

| URL | Purpose |
| --- | --- |
| http://localhost:5080/swagger | Swagger UI (also `/docs`) |
| http://localhost:5080/api/v1/health | Health |
| http://localhost:5080/api/v1 | API base |

**Dev seed** (non-production): phone `+2348000000001` · password `ChangeMe123!` · agency `DEMO-AGENCY`

**Auth (default):** `Auth:RequirePhoneVerification=false` — register activates immediately and returns tokens; login works with phone + password. Set `true` to require OTP verify before login.

Configure connection / JWT in `src/Lrp.Api/appsettings.json` (defaults target the root `docker-compose.yml` SA password).

**SQL Server Express (local):** after installing Express, point `Database:Host` at your instance (e.g. `localhost\\SQLEXPRESS` or `(localdb)\\MSSQLLocalDB` for LocalDB). Set `TrustServerCertificate: true` for dev. App and `revenue_collections` reporting use the same `Database:Database` catalog; run `dotnet ef database update` from `aspnet` (see migrations under `Lrp.Infrastructure/Persistence/Migrations`) or let dev seed call `MigrateAsync` on startup.

### Worker (forecast / anomaly jobs)

```powershell
dotnet run --project src/Lrp.Worker
```

Enqueue (admin JWT):

- `POST /api/v1/analytics/jobs/forecast?metricId=total_revenue`
- `POST /api/v1/analytics/jobs/anomaly?metricId=total_revenue`

## Implemented endpoints

- Auth: register, verify-phone, resend-code, login, refresh, logout  
- Users: `GET /users/me`  
- Dashboard: summary, geography  
- Chat: `POST /chat`, conversation list/get/delete  
- Analytics: query, forecasts, anomalies + job enqueue  
- WhatsApp: webhook verify/inbound (HMAC → tax chat reply), link (OTP verified), Meta Graph outbound when configured  
- Health  

## Ports (swap for production)

| Interface | Default |
| --- | --- |
| `IPayeIssuer` | Internal `LRP-PAYE-YYYY-XXXXXXXX` |
| `ILlmIntentMapper` | Keyword stub (analytics route) |
| `IChatLlmClient` | OpenRouter (Gemini models) or direct Gemini; grounded fallback without key |

### Chat — Nigerian tax intelligence

`POST /api/v1/chat` (Bearer auth)

```json
{ "message": "Explain PAYE remittance duties and penalties", "conversationId": null, "mode": "auto" }
```

Pipeline: retrieve curated NG tax knowledge → route intent → optional live SQL analytics → OpenRouter/Gemini synthesis (or grounded fallback).

Conversation history:

- `GET /api/v1/chat/conversations`
- `GET /api/v1/chat/conversations/{id}`
- `DELETE /api/v1/chat/conversations/{id}`

Linked WhatsApp inbound messages reuse the same chat pipeline and reply via Meta Graph (or log stub).

Set key (PowerShell):

```powershell
$env:Llm__ApiKey = "sk-or-..."          # OpenRouter
$env:Llm__Provider = "openrouter"
$env:Llm__Model = "google/gemini-2.0-flash-001"
# or:
$env:Llm__Provider = "gemini"
$env:Llm__ApiKey = "AIza..."
# WhatsApp Cloud API (optional):
$env:WhatsApp__Provider = "meta"
$env:WhatsApp__AccessToken = "EAAB..."
$env:WhatsApp__PhoneNumberId = "123..."
dotnet run --project src/Lrp.Api
```
| `IReportingQueryExecutor` | `SqlReportingQueryExecutor` → `revenue_collections` |
| `ISmsSender` | Log stub |
| `IEbsClient` | Stub |
| `IWhatsAppOutboundSender` | Log stub, or Meta Graph when `WhatsApp:Provider=meta` |
| `ISecretsProvider` | Environment variables |

Revenue answers are intended to come from **your EBS + Microsoft SQL Server reporting layer**, not banking core APIs. Banking ASP.NET integration stays at the gateway/identity boundary.

## Notes vs Nest

- Same error envelope: `{ statusCode, message, error, timestamp }`
- Opaque hashed refresh tokens + rotation
- Geography + agency enforced in services
- WhatsApp link verifies OTP against `phone_verifications` (stricter than Nest MVP)
- Job producers exist (`/analytics/jobs/*`) — Nest consumer had no enqueue path

See [`docs/ASPNET_MIGRATION.md`](../docs/ASPNET_MIGRATION.md) for the full blueprint.
