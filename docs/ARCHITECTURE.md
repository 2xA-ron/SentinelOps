# Architecture

![SentinelOps architecture](architecture.svg)

The same diagram as Mermaid (rendered natively by GitHub):

```mermaid
flowchart LR
    Browser["Browser<br/>React 19 · TanStack Start"]
    subgraph API["ASP.NET Core 8 API"]
        Endpoints["Minimal API endpoints"]
        Hub["SignalR hub /realtime"]
        Checker["MonitorCheckService<br/>(BackgroundService)"]
        Coord["CheckCoordinator<br/>incident state machine"]
        Alerts["AlertDispatcher"]
    end
    PG[("PostgreSQL<br/>EF Core + Npgsql")]
    Redis[("Redis<br/>SignalR backplane — optional")]
    Targets["Monitored HTTP endpoints"]
    Channels["ntfy · Slack · webhook<br/>(suppressed in DEMO_MODE)"]
    Agents["Remote agents — optional"]

    Browser <-->|REST| Endpoints
    Browser <-.->|WebSocket| Hub
    Endpoints <--> PG
    Checker -->|due checks| Targets
    Checker --> Coord
    Coord --> PG
    Coord -->|events| Hub
    Coord --> Alerts
    Alerts -.-> Channels
    Hub <-.-> Redis
    Agents <-.->|/api/agents/*| Endpoints
```

## Request and event flow

1. **Create a monitor.** `POST /api/monitors` stores it in PostgreSQL. In `DEMO_MODE` the URL must point at an allowlisted local host.
2. **Run checks.** `MonitorCheckService` wakes every 5 seconds, asks `CheckCoordinator` which monitors are due for its region, and runs each through `HttpChecker` (method, headers, body, timeout and expected status codes are per monitor).
3. **Record the result.** `CheckCoordinator.RecordResultAsync` persists the check, updates per-region consecutive-failure counters, uptime and p95, and publishes a `ReceiveCheckEvent` over SignalR.
4. **Detect incidents.** Three consecutive failures in a region open an incident (`detected`). A passing check moves it to `monitoring` (`recovered`). If it stays healthy across every region for five minutes it auto-resolves; a failure during that window reopens the same incident instead of creating a duplicate.
5. **Notify.** Incident changes publish `ReceiveIncidentEvent` to connected browsers and are handed to `AlertDispatcher`, which sends to every enabled channel. A failing channel is logged and never fails the check that triggered it.

## Components

| Component | Responsibility | Source |
| --- | --- | --- |
| Minimal API | REST endpoints, DTO mapping, CORS, optional `X-Origin-Secret` guard | `backend/SentinelOps.Api/Program.cs`, `Services/OriginGuard.cs` |
| `MonitorCheckService` | Timer-driven check loop and agent heartbeat; also callable via `POST /internal/tick` | `Services/MonitorCheckService.cs`, `Services/CheckScheduling.cs` |
| `CheckCoordinator` | Shared check bookkeeping and incident state machine, used by the in-process agent and by remote agents | `Services/CheckCoordinator.cs` |
| `HttpChecker` | The outbound HTTP probe | `Services/HttpChecker.cs` |
| `AlertDispatcher` | ntfy / Slack / webhook delivery | `Services/AlertDispatcher.cs` |
| `RemoteAgentService` | Optional separate process that polls the API for due checks and reports results (`AGENT_SHARED_SECRET` auth) | `Services/RemoteAgentService.cs` |
| `DemoMode` | Allowlisted outbound traffic, alert suppression, local-infrastructure check | `Services/DemoMode.cs` |
| Frontend | TanStack Start app; typed REST client plus SignalR provider that invalidates TanStack Query caches | `src/lib/api/real.ts`, `src/lib/realtime/RealtimeProvider.tsx` |

## Data model

`Monitors`, `CheckResults`, `Incidents`, `IncidentEvents`, `Agents`, `MonitorRegionStates` (per-monitor, per-region counters), `Settings` and `NotificationChannels`. Array and dictionary properties use PostgreSQL `text[]`, `integer[]` and `jsonb` columns (see `Data/AppDbContext.cs`).
