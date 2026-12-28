# SentinelOps

A self-hosted uptime and incident-response dashboard. It runs scheduled HTTP checks against your endpoints, stores the history in PostgreSQL, opens and recovers incidents automatically, and streams every result to the browser in real time over SignalR.

**Stack:** ASP.NET Core 8 (C#) · EF Core + PostgreSQL · SignalR (optional Redis backplane) · React 19 + TypeScript · TanStack Start/Router/Query · Tailwind CSS · xUnit

<p align="center">
  <img src="docs/screenshots/dashboard.png" alt="SentinelOps dashboard with an active incident and live activity feed" width="860">
</p>

| Monitor detail | Incident timeline |
| --- | --- |
| ![Monitor detail with latency chart and check history](docs/screenshots/monitor-detail.png) | ![Incident timeline with detect, acknowledge, note and recover events](docs/screenshots/incident-detail.png) |

More: [monitors](docs/screenshots/monitors.png) · [status page](docs/screenshots/status-page.png) · [settings and alert channels](docs/screenshots/settings.png) · [agents](docs/screenshots/agents.png) · [mobile layout](docs/screenshots/dashboard-mobile.png). All screenshots were captured from the local demo against fictional services.

## What it does

- **Monitors:** HTTP/HTTPS checks with per-monitor method, headers, body, timeout, interval and expected status codes. Create, edit, pause and delete.
- **Incident detection:** three consecutive failures from a region open an incident. Recovery moves it to *monitoring*; after five healthy minutes across all regions it auto-resolves, and a relapse during that window reopens the same incident rather than creating a duplicate.
- **Incident workflow:** acknowledge, resolve, and add notes; every transition is written to an incident timeline.
- **Real time:** check results, heartbeats and incident events are pushed over SignalR; the UI shows connection state and can pause or simulate a disconnect.
- **Alerting:** ntfy, Slack and generic webhook channels, with a "send test" action. A failing channel is logged and never fails the check that triggered it.
- **Metrics:** availability and p50/p95/p99 latency per time range, a dashboard summary, and a public-style status page preview.

## Architecture

![SentinelOps architecture](docs/architecture.svg)

Details, the event flow and a Mermaid version of this diagram are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Run it locally

Prerequisites: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), Node.js 22, Docker, and a POSIX shell (Linux, macOS or WSL) because the npm demo scripts use `VAR=value command` syntax.

```sh
# 1. PostgreSQL + Redis, bound to 127.0.0.1 (throwaway demo credentials)
docker compose -f backend/docker-compose.demo.yml up -d

# 2. API in demo mode -> http://localhost:5283 (Swagger UI at /swagger)
npm run demo:api

# 3. Fictional monitoring target -> http://127.0.0.1:8099   (new terminal)
npm run demo:target

# 4. Frontend -> http://127.0.0.1:5173                     (new terminal; start the API first)
npm ci && npm run dev

# 5. Create three demo monitors pointed at the local target
curl -X POST http://localhost:5283/api/demo/seed
```

Open <http://127.0.0.1:5173>. To watch the incident lifecycle, break and then repair the fictional "checkout" service:

```sh
curl -X POST http://localhost:8099/control/down   # ~30 s later: incident opens, alert is logged (not sent)
curl -X POST http://localhost:8099/control/up     # incident moves to "monitoring", then auto-resolves
```

The dashboard loads its data on the server, so with no API running it shows an error page instead of the dashboard. If ports 5432 or 6379 are already in use, set `SENTINELOPS_PG_PORT` / `SENTINELOPS_REDIS_PORT` for `docker compose`, and pass a matching `CONNECTION_STRING` / `REDIS_CONNECTION` to the API. Redis is optional: without `REDIS_CONNECTION` SignalR runs in memory.

## Tests and checks

```sh
dotnet test backend/SentinelOps.sln      # xUnit tests, no Docker required
npm run typecheck && npm run lint && npm run build
```

The backend tests cover the REST API, the SignalR hub, the incident lifecycle, alert dispatch, the origin-secret guard and demo-mode safety. They run in-process against in-memory SQLite. CI ([.github/workflows/ci.yml](.github/workflows/ci.yml)) runs the same build, test, typecheck, lint and build steps plus a container image build and a secret scan. It deploys nothing and uses no credentials beyond the default read-only `GITHUB_TOKEN` (used by the secret-scan job).

## Demo mode vs. a normal deployment

`DEMO_MODE=true` (set by `npm run demo:api`) makes the demo safe to run anywhere:

| | Demo mode | Normal (unset) |
| --- | --- | --- |
| Outbound checks | Only `localhost`, `127.0.0.1`, `::1` (extend with `DEMO_ALLOWED_HOSTS`); redirects disabled | Any URL |
| Monitor URLs | Anything else is rejected with `400` | Unrestricted |
| Alert delivery | Suppressed and logged | ntfy / Slack / webhook |
| Database / Redis | API refuses to start unless every endpoint is local | Any |
| Seed endpoint | `POST /api/demo/seed` available | Development environment only |

`DEMO_MODE` accepts `true`/`false` (also `1`/`0`, `yes`/`no`, `on`/`off`); any other value stops the API from starting rather than silently running in normal mode, and demo mode cannot be combined with remote-agent mode.

The outbound restriction is enforced in the HTTP connection layer, not just by validating URLs: the hostname being dialled is matched exactly against the allowlist when each connection opens, and redirects are disabled. It is a hostname allowlist, not an IP-level firewall. It trusts `localhost` and any `DEMO_ALLOWED_HOSTS` entry without checking where they resolve, and it covers the API's monitor-check and alert HTTP clients only. Only add hosts you control to `DEMO_ALLOWED_HOSTS`. See [`DemoMode.cs`](backend/SentinelOps.Api/Services/DemoMode.cs) and its tests.

Other configuration (all optional): `CONNECTION_STRING`, `REDIS_CONNECTION`, `FRONTEND_ORIGINS` (extra CORS origins), `ORIGIN_SECRET` (require an `X-Origin-Secret` header), `AGENT_SHARED_SECRET` and `ORCHESTRATOR_URL` (remote agents and `/internal/tick`), `NTFY_TOKEN`, `BACKGROUND_CHECKS`. Frontend: `VITE_API_BASE_URL` (see `.env.example`).

## Engineering decisions and trade-offs

- **One incident state machine.** `CheckCoordinator` owns check bookkeeping and incident transitions for both the in-process agent and remote agents, so there is a single code path to test.
- **Optional Redis backplane.** SignalR needs a shared bus only when the API runs as several instances; the Redis dependency is therefore opt-in via `REDIS_CONNECTION`.
- **Scheduler flexibility.** Checks run from a `BackgroundService` timer by default, and `POST /internal/tick` lets an external scheduler drive them on platforms that throttle idle CPU.
- **Events invalidate queries.** SignalR messages invalidate TanStack Query caches instead of patching them. That costs an extra refetch but keeps the REST API the single source of truth.
- **PostgreSQL arrays and `jsonb`.** Tags, regions and headers are stored natively instead of in join tables: simpler for a single-user tool, at the cost of portability.
- **Demo safety at the connection layer** rather than only validating input (see above).

## Known limitations

- **No authentication.** It is a single-user tool. Do not expose the API to an untrusted network; `ORIGIN_SECRET` plus a reverse proxy is the supported way to lock it down. Outside demo mode a monitor URL can point anywhere the API host can reach, including internal networks, so treat write access to the API as trusted access.
- **`EnsureCreated`, no migrations.** The schema is created only when the database is empty. Adding a table later requires manual DDL; EF Core migrations are the obvious next step.
- **Tests run on SQLite, not PostgreSQL.** Postgres-specific behaviour (native arrays, `jsonb`, `DateTimeOffset` ordering) is not covered by the automated suite. There are no frontend or end-to-end tests.
- **Alert channels:** email and PagerDuty channel types are stored but not delivered.
- **Scale:** due-check claiming is optimistic and assumes one poller per region.
- **Dependencies:** `npm audit` and `dotnet list package --vulnerable` reported no known advisories when the snapshot was prepared (2026-12-22). New advisories appear over time, so CI re-checks both on every run. The frontend build uses pre-release Nitro (`3.0.x-beta`) through `@lovable.dev/vite-tanstack-config`, with an npm `overrides` entry to satisfy that package's optional peer range.
- **Fonts:** the UI loads Inter and IBM Plex Mono from Google Fonts, the only third-party request the browser makes.
- **Remote-agent mode** (separate processes that poll the API) is implemented but not exercised end to end: the tests cover only its authentication and guard-exemption rules, and the demo runs the in-process agent.

## Project layout

```
backend/SentinelOps.Api         ASP.NET Core API, SignalR hub, background services
backend/SentinelOps.Api.Tests   xUnit tests
backend/docker-compose.demo.yml Local PostgreSQL + Redis
demo/target-server.mjs          Fictional monitoring target for the demo
src/                            React / TanStack Start frontend
docs/                           Architecture notes, diagram, screenshots
```

## Development approach

SentinelOps originated from a Lovable-generated frontend scaffold: a React/TanStack Start UI running on mock data, with no backend. I developed the application from there using AI-assisted engineering workflows, including Claude Code, with responsibility for architectural decisions, backend implementation, system integration, testing and validation. The ASP.NET Core API, the real API client and SignalR integration, the incident lifecycle, alerting, the demo mode, the tests and the CI workflow were all built after the scaffold. This repository is a clean snapshot, so the earlier development history is not included.

Third-party components are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). No license has been chosen for this repository yet.
