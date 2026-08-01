# D2STServer — Handoff / Continuation Guide

This document is a complete snapshot of the project so **any developer or AI can
continue in a fresh chat** without prior context. It states what exists, why,
how to build/run/test, and exactly what remains.

- **Repo:** https://github.com/sosa93max-sketch/D2STServer (private)
- **Owner:** sosa93max-sketch
- **Language/stack:** C# / .NET 10, ASP.NET Core Minimal API, protobuf-net, EF Core + SQLite, xUnit.

---

## 1. Goal

Build a fresh, well-designed **Dota 2-only** private backend: an emulated Steam
service + **Game Coordinator (GC)** for AppID 570. It is meant to be used with:

- **D2MaxLauncher** — WPF launcher (separate repo `sosa93max-sketch/D2MaxLauncher`).
- A **Steamworks client shim** injected into `dota2.exe` (reference repo
  `sosa93max-sketch/steam_api`) that translates Steam API calls into HTTP calls
  against this server.

It is a ground-up redesign inspired by the older `sosa93max-sketch/SKY_server`
(kept only as a reference), intentionally **Dota-only**, cleaner, and with GC
logic in **C#** (no TypeScript scripting VM).

**Immediate priority:** full support for **Dota 2 7.22g** (the build the user has
for testing), while keeping the design ready to add more builds later.

- 7.22g `steam.inf`: `ClientVersion=3756`, `ServerVersion=3756`,
  `SourceRevision=5339971`, `VersionDate=Sep 06 2019`, `appID=570`.

---

## 2. Architecture

```
dota2.exe ── steam_api shim ──HTTP──▶ D2ST.Api  (ASP.NET Core Minimal API)
                                        │
   ┌────────────────────────────────────┼───────────────────────────────┐
   │ D2ST.Steam  (auth/session)          │ D2ST.GameCoordinator (GC 570)  │
   │ D2ST.Persistence (EF Core + SQLite) │   GcRouter + IGcMessageHandler │
   └────────────────────────────────────┴───────────────────────────────┘
                     D2ST.Protocol (protobuf-net contracts, version profiles, codec)
                     D2ST.Core     (domain models)
```

Project responsibilities and dependency direction (leaf → host):

| Project | Responsibility | References |
| --- | --- | --- |
| `D2ST.Core` | Domain models: `SteamAccount`, `SteamSession`, `GcMessage`. | — |
| `D2ST.Protocol` | protobuf-net GC contracts, message ids, `GcConnectionStatus`, `IGcProtoCodec`, `VersionProfile(s)`. | protobuf-net |
| `D2ST.Persistence` | `AccountEntity`, `D2stDbContext`, DI ext. | Core, EF Core Sqlite |
| `D2ST.Steam` | `ISteamAuthService`/`SteamAuthService` (PBKDF2, register-on-first-login). | Core, Persistence |
| `D2ST.GameCoordinator` | `GcContext`, `IGcMessageHandler`, `GcRouter`, `GameCoordinatorService`, `ClientHelloHandler`, DI ext. | Core, Protocol |
| `D2ST.Api` | Minimal API host, endpoints, DI wiring, DB bootstrap. | all of the above |
| `D2ST.Tests` | xUnit tests. | Core, Protocol, GameCoordinator |

Design rules being followed:
- **Shared protobuf** across builds (GC message ids and field numbers are stable
  between 2019 and today); only version-divergent handshake **behaviour/constants**
  live in `VersionProfile`.
- Handlers are small, one per message type, registered via DI and dispatched by
  `GcRouter`. Unknown messages are logged (not fatal) — that log is how you
  discover what a build actually needs.

---

## 3. What is implemented (done)

A working **vertical slice**, all unit-tested and verified running:

1. **Login** — `POST /api/auth/login` `{username,password}`. Registers unknown
   users on first login; passwords stored as salted PBKDF2 (never plaintext).
   Returns `{ steamId, accountId, token }`. Wrong password → `401`.
2. **GC handshake** — `POST /api/gamecoordinator/exchange` with a `GCClientHello`
   (msgType `4006`) returns the real 3-packet sequence:
   - `4009` ConnectionStatus = `NoSessionInLogonQueue`
   - `4004` ClientWelcome (`version`, `game_data` = `CMsgDOTAWelcome`), `targetJobId` echoes the request's `sourceJobId`
   - `4009` ConnectionStatus = `HaveSession`
3. **Version profiles** — `VersionProfiles.Resolve(clientVersion)` returns
   `V722g` for `clientVersion in [1, 3756]`, else `Modern`. Wired into the
   welcome via `GcContext.Profile`.
4. **Poll** — `POST /api/gamecoordinator/poll` drains server-pushed messages
   (queue exists via `GameCoordinatorService.Enqueue`; nothing pushes yet).
5. **Version endpoint** — `GET /api/version` → `{ "version": "0.1.0" }` for the
   launcher compatibility check.
6. **Persistence** — EF Core + SQLite; schema created at startup via
   `EnsureCreated()` (see caveat in §6).

### Verified this session
- `dotnet build D2STServer.sln -c Release` → clean (0 warnings; warnings-as-errors on).
- `dotnet test` → **8/8 passing** (`VersionProfileTests`, `GcHandshakeTests`).
- Live smoke test (server running):
  - `GET /api/version` → `{"version":"0.1.0"}`
  - login (neo/matrix) → `{"steamId":76561197960265729,"accountId":1,"token":"..."}`
  - login wrong password → `401`
  - exchange ClientHello(clientVersion=3756, sourceJobId=42) → 3 messages, welcome `targetJobId=42`, `version=3756`.

---

## 4. Build / run / test

Requires the **.NET 10 SDK**. (A repo blueprint installs it automatically in
future Devin sessions and runs `dotnet restore`.)

```bash
dotnet restore D2STServer.sln
dotnet build   D2STServer.sln -c Release
dotnet test    D2STServer.sln -c Release
# run the API (avoid launchSettings overriding the port):
dotnet run --project src/D2ST.Api --no-launch-profile --urls "http://127.0.0.1:5199"
```

Manual checks:
```bash
curl -s http://127.0.0.1:5199/api/version
curl -s -X POST http://127.0.0.1:5199/api/auth/login \
  -H 'Content-Type: application/json' -d '{"username":"neo","password":"matrix"}'
curl -s -X POST http://127.0.0.1:5199/api/gamecoordinator/exchange \
  -H 'Content-Type: application/json' \
  -d '{"accountId":1,"clientVersion":3756,"msgType":4006,"body":"","sourceJobId":42}'
```

---

## 5. Key files (where to look / edit)

- Version selection: `src/D2ST.Protocol/Versioning/VersionProfiles.cs`
  (`Legacy722gMaxClientVersion = 3756`, `Resolve`).
- Handshake logic: `src/D2ST.GameCoordinator/Handlers/ClientHelloHandler.cs`.
- Protobuf contracts (minimal subset): `src/D2ST.Protocol/Dota/Contracts.cs`.
- GC message ids: `src/D2ST.Protocol/Dota/GcMsg.cs` (4004/4006/4009).
- Dispatch + unhandled logging: `src/D2ST.GameCoordinator/GcRouter.cs`.
- HTTP surface + DB bootstrap: `src/D2ST.Api/Program.cs`.
- Auth: `src/D2ST.Steam/SteamAuthService.cs`.
- API DTOs: `src/D2ST.Api/Contracts/ApiContracts.cs`.

### HTTP contract (current)
- `GET  /api/version` → `{ version }`
- `POST /api/auth/login` → `{ steamId, accountId, token }` | `401`
- `POST /api/gamecoordinator/exchange` `{ accountId, clientVersion, msgType, body(base64), sourceJobId? }`
  → `{ messages: [{ msgType, body(base64), targetJobId?, sourceJobId? }] }`
- `POST /api/gamecoordinator/poll` `{ accountId, clientVersion }` → same message shape.

> Note: this HTTP shape is our own; it must eventually match what the
> `steam_api` shim actually sends. Reconcile against `steam_api`'s `APIClient`
> (`/api/gamecoordinator/exchange|poll`) before real client testing.

---

## 6. What's missing / next steps (roadmap)

Ordered roughly by dependency. Each is a separate branch + PR.

1. **Full GC protobuf contract set.** Replace the hand-written subset in
   `Contracts.cs` with contracts generated from Valve's `.proto`
   (`SteamDatabase/GameTracking-Dota2`, pin a commit near Sep 2019 for 7.22g),
   via `protobuf-net` protogen, into `D2ST.Protocol`. Add the full `EDOTAGCMsg`
   id set (currently only 4004/4006/4009).
2. **Reconcile HTTP contract with `steam_api`.** Confirm exact request/response
   JSON the shim expects for exchange/poll (job ids, appId, gameserver flag,
   protobuf mask `0x80000000`). Adjust DTOs in `D2ST.Api`.
3. **SO caches / welcome payload.** Build the real `CMsgClientWelcome`
   `outofdate_subscribed_caches` (game account SO type `2002`, Dota Plus `2012`
   gated by `VersionProfile.IncludeDotaPlus`, econ caches). Reference the old
   SKY_server `GC/570/modules/Auth.ts` + `InventorySos.ts` for the SO layout
   (`SOCACHE_FILE_VERSION=20`, owner soid, service ids 0/1).
4. **More handlers.** Add `IGcMessageHandler`s for what 7.22g sends after the
   welcome (profile card, inventory/econ, party, lobby, matchmaking, chat).
   Drive this **empirically** from `GcRouter`'s "Unhandled GC message" logs
   while running the real client.
5. **Sessions.** Track authenticated sessions/tokens (currently the token is
   issued but not validated on GC calls); tie `accountId` on exchange to a real
   session.
6. **EF Core migrations.** Replace `Database.EnsureCreated()` in `Program.cs`
   with real migrations before the schema needs to evolve with data.
7. **steam_api interface coverage for 7.22g.** With the real client, capture
   `Not found Interface for ...` logs and ensure the shim exposes the interface
   versions 7.22g requests (SteamClient017+, SteamUser019+, etc.).
8. **Networking (SDR/P2P), dedicated servers, cosmetics** — later phases.
9. **D2MaxLauncher wiring.** Point the launcher at this server; reuse the
   existing `/api/version` compatibility check (launcher already rejects login
   on version mismatch).

### How to validate 7.22g end-to-end (must be on Windows with the real client)
```
GCClientHello → ConnectionStatus(NoSessionInLogonQueue) → ClientWelcome → ConnectionStatus(HaveSession)
```
then verify profile, inventory/cosmetics, party, lobby, matchmaking. **This
cannot be validated on Linux / from code alone** — it needs the actual Dota
7.22g client + the compiled `steam_api` shim on Windows.

---

## 7. Constraints & conventions

- Branch per change; do **not** commit to `main` directly (the initial import
  was the exception to bootstrap the empty repo). Open PRs.
- No destructive git (`reset --hard`, `clean -fd`), no `git add .`, no `--no-verify`.
- Keep `TreatWarningsAsErrors` green.
- Don't claim 7.22g compatibility without a real-client test.
- Related repos for reference: `SKY_server` (old full server), `steam_api`
  (client shim), `D2MaxLauncher` (launcher).

---

## 8. Status summary

**Working:** clean modular solution, login+register, GC 3-packet handshake with
ClientVersion→profile selection, poll queue, version endpoint, SQLite
persistence, 8 passing tests, environment blueprint. **Not done:** everything in
§6. This is a solid foundation, **not** a complete GC.
