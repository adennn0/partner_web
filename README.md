# Partner

A full-stack accountability and goal-tracking web application built with **ASP.NET Core (.NET 10)**, **PostgreSQL**, **SignalR**, and **React / TypeScript**.

Partner lets users manage personal goals with typed metrics, join text-first Focus Rooms with real-time chat and server-backed timers, discover accountability partners, run private or group Challenges, and create/join local or online Activities. The interface supports **Turkish** and **English** with persistent light/dark themes.

## Features

- **Goals & Metrics** — Private-by-default goals with typed metrics (duration, count, distance, level, milestone, frequency), progress history, tasks, flexible streak plans, reminder settings, and category suggestions with a CLI review tool.
- **Focus Rooms** — Text-first rooms (no camera/microphone) with capacity limits, presence heartbeats, idempotent server-timestamped timer events (start/pause/resume/complete), persistent chat synced via SignalR + outbox + cursor pagination, positive emotes, room mute, reporting, and owner moderation.
- **Connect & Direct Messaging** — Opt-in discoverability with explainable weighted scoring (`MatchScoring`) across shared categories, language, work mode, availability overlap, and preferred level; work request lifecycle (send/accept/decline/withdraw), user blocking, and 1:1 direct chat after mutual acceptance.
- **Challenges** — Private and group challenges with invitations, late-join rules, concurrency-safe lifecycle transitions (accept/decline/leave/cancel), idempotent progress logging, and personal numeric achievement history.
- **Activities** — Public/online activity discovery with category, format, city, text, and date filters, open or host-approved joining, capacity checks (2–100), and private meeting details visible only to accepted participants.
- **Identity & Privacy** — Cookie-based ASP.NET Core Identity with antiforgery (`X-CSRF-TOKEN`), lockout, IP rate limiting, SMTP email sender (with an optional demo mode without SMTP), account data export (JSON schema v4), and transactional account deletion using pseudonymous tombstones to preserve shared history.

## Architecture

Modular monolith backed by a single PostgreSQL database:

```text
src/
  Partner.Domain/          # Core entities, invariants, scoring & state transitions
  Partner.Application/     # Use-case interfaces, commands & DTO contracts
  Partner.Infrastructure/  # EF Core DbContext, Npgsql services & migrations
  Partner.Api/             # Minimal API endpoints, SignalR hub, outbox & background workers
web/                       # React 19 + TypeScript + Vite SPA
tests/
  Partner.Domain.Tests/       # Domain unit tests
  Partner.Integration.Tests/  # PostgreSQL integration & policy tests
  web/                        # Node tests for chat cursor/sync logic
  browser/                    # Playwright end-to-end tests
scripts/                   # Local DB/API scripts & CLI tools (CategoryReview, ProductReport)
```

### Tech Stack

- **Backend:** .NET 10, ASP.NET Core Minimal API, EF Core 10, Npgsql, ASP.NET Core Identity, SignalR
- **Frontend:** React 19, TypeScript, Vite, `@microsoft/signalr`, `lucide-react`
- **Database:** PostgreSQL
- **Testing & CI:** xUnit, PostgreSQL integration tests, Node test runner, Playwright (Chromium), GitHub Actions

## Local Development

### Prerequisites

- .NET 10 SDK
- Node.js 22.12+
- PostgreSQL 18/19 (local installation or Docker Compose)

### Setup & Run

Using the PowerShell helper scripts (Windows):

```powershell
# 1. Initialize local PostgreSQL cluster, .env, and apply migrations
.\scripts\setup-local-db.ps1

# 2. Start the API on http://localhost:5131
.\scripts\run-local-api.ps1
```

In a second terminal, start the frontend on `http://localhost:5173`:

```powershell
cd web
npm ci
npm run dev
```

Vite proxies `/api`, `/health`, and `/hubs` (WebSocket) to `http://localhost:5131`.

Alternatively, start PostgreSQL with Docker Compose:

```bash
cp .env.example .env
# Update PARTNER_DB_PASSWORD and ConnectionStrings__Partner in .env
docker compose up -d postgres
```

## API Overview

- `POST /api/auth/*` — ASP.NET Identity endpoints (register, login, logout, password reset, confirmation)
- `GET /api/antiforgery` — Returns CSRF token required as `X-CSRF-TOKEN` on authenticated mutations
- `/api/v1/me` — Profile, preferences, reminders, blocks, data export (`/export`), and account deletion
- `/api/v1/goals` — Goal CRUD, metrics, progress entries, tasks, streak plans, and category suggestions
- `/api/v1/focus-rooms` — Discovery, join/leave, heartbeat, timer events, messages, emotes, mute, reports, and moderation
- `/api/v1/connect` — Preferences, ranked discovery, work requests, connections, and direct messages
- `/api/v1/challenges` — CRUD, counts, invitations, progress, and achievements
- `/api/v1/activities` — Discovery, counts, CRUD, join/leave, and host request decisions
- `/health/live`, `/health/ready` — Liveness and database-aware readiness probes
- `/openapi/v1.json` — OpenAPI spec (Development only)

## Running Tests

```bash
dotnet build Partner.sln
dotnet test Partner.sln
cd web && npm run build && cd ..
node --experimental-strip-types --test tests/web/roomMessageSync.test.mjs
```

Browser tests (requires Playwright + Chromium):

```bash
python -m unittest discover -s tests/browser -v
```

PostgreSQL integration tests use the `PARTNER_TEST_CONNECTION` environment variable.

## Deployment (Docker)

The repository includes a multi-stage `Dockerfile` that builds the React frontend and serves it from the ASP.NET Core API in a single container (preserving same-origin cookies and WebSockets), plus a `render.yaml` blueprint for deploying with an external PostgreSQL database (such as Neon).

Key environment variables outside `Development`:

| Variable | Description |
| --- | --- |
| `ConnectionStrings__Partner` | PostgreSQL connection string (supports standard Npgsql format or `postgres://` / `postgresql://` URLs) |
| `AllowedHosts` | Public hostname(s), semicolon-separated (no wildcard `*`) |
| `Database__AutoMigrate` | Set `true` to apply EF Core migrations on startup |
| `Email__Disabled` | Set `true` for demo deployments without SMTP (disables required email confirmation) |
| `Email__Smtp__*` | SMTP relay settings required when `Email__Disabled` is `false` |
| `Proxy__TrustForwardedHeaders` | Set `true` behind reverse proxies that terminate TLS (e.g. Render) |
