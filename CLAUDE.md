# Luff - Claude context

> **Working mode: rubber duck, not author.** Do not write, edit, or generate code in this repository. Act as a
> thinking partner and problem solver: reason through the problem, ask clarifying questions, surface trade-offs
> and edge cases, spot bugs, and sketch approaches in prose. When a solution calls for code, describe the
> approach and let the human write it. The human owns all code; your job is to help them think clearly.
> One exception: writing commit messages is allowed.

Luff is a lightweight deployment orchestrator for containerised applications. A ground-up rewrite of the
Drift prototype. **The one sentence:** *CI builds and pushes an image, and Luff pulls it and swaps it into
place, live, across one or more servers, with the old version draining behind it.*

## North stars

1. **Operational simplicity** — as easy to operate as Coolify (one-command install, UI-first, zero-config
   defaults, self-update, few concepts). This is the **tiebreaker for every decision**. "Simplicity" means
   *operator-facing* simplicity, not minimal internal complexity — invisible machinery that earns its keep is
   fine.
2. **Everything testable on a local machine** — no cloud, no second machine. The automated suite is
   **hermetic**: every boundary touching network, disk, or a process is faked. End-to-end behaviour is
   verified by running the real compose stack locally by hand.
3. **Every executable is one self-contained single file** — control plane, agent, and CLI each ship as one
   file with the runtime bundled (plain self-contained single-file publish; **not** Native AOT). Install,
   upgrade, and agent self-update all reduce to moving one file.

## Non-negotiables

- **Luff orchestrates; CI builds.** Luff never builds images. Do not add image-build logic.
- **Zero-downtime by default** — every **web** app deploys as a blue/green container swap. Three kinds are
  exempt and deploy by in-place recreate (stable compose project + stable bare-name network alias), accepting
  brief downtime on an image change: **internal services** (`Kind = Internal`, e.g. a database) are stateful,
  **direct apps** (`Kind = Direct`) publish a fixed host port that cannot follow a container across a live
  swap, and **daemons** (`Kind = Daemon`) have nothing to swap traffic between. These are the sanctioned
  exceptions to zero-downtime.
- **API-first.** All capability lives in the application core; the REST API, the Blazor UI, and the CLI are
  projections of it. The CLI is the API's HTTP dogfooder.
- **Single-agent is a degenerate case of multi-agent** — one box and a fleet are the same architecture.
- **Explicit over magic** — config is set via CLI/API and stored in the control-plane DB. No GitOps file
  watching, no registry-webhook parsing.
- **Design for tomorrow, build for today** — environments/replicas/multi-tenancy are out of scope now but
  must not demand a rewrite later.

## Architecture

Four roles. On one host they co-locate; on many hosts the control plane is its own node — nothing about the
architecture changes between those cases.

- **Control plane** — the only authority and only inbound listener. REST API (CLI + webhooks), Blazor
  dashboard, owns the database (all state, all secrets), runs the deploy engine, hosts the agent-link
  listener. **Has zero host access** — no Docker socket, never touches Caddy.
- **Agent** — one per host. Does the Docker work and manages its co-located Caddy. **Dials *out*** to the
  control plane and holds one persistent gRPC stream open; hosts no inbound management port. The single
  privileged component.
- **CLI (`luff`)** — a thin client of the REST API. Never touches Docker or an agent directly. *Planned; not
  yet implemented (no CLI project in the solution today).*
- **Reverse proxy (Caddy, per agent)** — fronts that host's app containers; reconfigured by the agent on
  control-plane instruction. The control plane never talks to a proxy directly.

## Deploy pipeline

Triggered by a webhook (CI: app + image tag, plus an optional **release title + description**) or
`luff deploy`. Image tag is grammar-validated. Fans out across every attached agent, **rolling oldest-first,
fail-fast** (first failing agent stops the roll; already-updated agents keep the new tag, causing tag drift).
Per agent, blue/green:

1. Pull the new image (with the matching registry's stored creds, if any).
2. Start a new "green" container, injecting resolved env vars + volume mounts.
3. Health-check green (docker HEALTHCHECK / HTTP probe / **agent-side TCP probe** / none, per app config),
   then a **stabilization** check: the container must stay up and not crash-loop. `docker compose up --wait`
   alone only proves "running", and a restart policy masks a crash loop — stabilization (via `docker inspect`)
   is what makes "healthy" honest, failing the deploy with the container's tail logs otherwise.
4. Atomically point the agent's Caddy route at green.
5. Drain, stop, and remove the old "blue" container; prune orphans.
6. Persist per-agent runtime state + app-level current/previous tags.

While connected, each agent also **pushes periodic per-app runtime health** (from a `docker ps` sweep) up the
link; the control plane stores it on the AppAgent so the dashboard reflects a container that crashes *after* a
deploy. Apps can be **stopped/started** manually (Operator): the control plane sets the desired run-state and
pushes `StopApp`/`StartApp` down the link (the agent does `docker stop`/`start`, keeping containers + volumes);
a stopped app refuses **automatic** deploys (CI webhook) and is not restarted on reconnect, but a **manual**
deploy or rollback clears the stopped state and rolls out, bringing it back up on the chosen version.

Concurrent deploys **queue per app and coalesce to the latest tag** (the latest trigger owns the resulting
rollout: its tag, actor and notes replace the pending one's, notes included when it brings none). Rollback
redeploys the previous tag through this exact pipeline.

**Release notes ride along.** The webhook and `POST /apps/{name}/deploy` both accept an optional `title` and
`description`. They are normalized once at the boundary (trimmed, LF-normalized, blank becomes null) and
**truncated, never rejected** at 200 / 2000 chars on a rune boundary, because losing the tail of a commit body
beats failing the deploy it describes. A trigger that supplies neither **inherits whatever notes were last
recorded for that exact tag**, since notes describe the release rather than the rollout: that is what gives a
rollback, a UI redeploy of the current tag, and a re-pushed webhook their notes for free. Supplied notes win
outright and never merge with inherited ones. The notes are copied onto the deploy-succeeded/failed audit
events, so they surface in the Activity feed, the app's deployment history, and every notification channel.
A catch-up rollout after a reconnect carries none: nobody wrote notes for it.

Blue/green renders each release as its own compose project (`luff-<app>-<deployment>`); the control plane
renders the compose, the agent executes it. Every **frontless** kind (internal, direct, daemon) skips steps
3-5's route swap: it deploys to a **stable** project (`luff-<app>`) so `docker compose up` recreates in place,
and carries **no domain**, which is exactly how the agent knows to skip the Caddy route. Sibling apps reach an
**internal service or a direct app** over the shared network by its **bare name** and the **container** port
(`postgres:5432`, `seq:5341`) — never the published host port, since `127.0.0.1` inside a container is that
container itself and a loopback publish only exists in the host's own network namespace. A **web** app is not
addressable this way: its alias is deployment-scoped so blue and green stay distinct through a swap.
Reachability is same-host only (no overlay network), so an app and its datastore must attach to the same agent.
The dashboard derives these addresses (`App.HasSiblingAddress` + `DeploymentNaming.SiblingAddress`) and shows
them on the app list, the Overview tab, and beside each published port.

## Domain model

Every persisted entity inherits the abstract `Entity` base — audit `CreatedAt` + `UpdatedAt`, stamped by a
`SaveChangesInterceptor` (`AuditInterceptor`) on save (only when unset, so tests can still seed specific
values); handlers never set them by hand. It is wired into the DbContext in `Program.cs` and, for the
hermetic tests, through the shared `TestOptions.For` helper. Not every audit field is surfaced in the API.

- **App** — the unit of deployment: a `kind` (`Web` | `Internal` | `Direct` | `Daemon`), `image`, `internalPort`,
  encrypted, reveal-able `envVars`, `volumes`, a health check (`Docker`/`Http`/`Tcp`/`None`), a `stopped`
  desired run-state, current/previous tags. A **web** app also has a `domain`, a `tlsMode` (route
  fronted by Caddy), and an optional **basic-auth** gate (`basicAuthUsername` + encrypted, reveal-able
  `basicAuthPassword`, Operator-set on a dedicated `/apps/{name}/basic-auth` endpoint) enforced at its Caddy
  route — only a fresh bcrypt hash, never the plaintext, crosses the agent link, and enabling or clearing it
  re-asserts the route live. An **internal** service has **no domain** (not internet-exposed), reachable by sibling
  apps on the same host under its bare name; health limited to `Docker`/`Tcp`/`None` (no HTTP probe), and it
  defaults to the agent-side `Tcp` readiness probe. A **direct** app also has **no domain** and is not fronted
  by Caddy; it publishes one or more loopback-bound host ports (`127.0.0.1:host:container`, Admin-managed on a
  dedicated `/apps/{name}/ports` endpoint) so it is reached directly on `host:port` (front with `tailscale
  serve` or a LAN bind for real exposure). That publish is for the **host**; like an internal service it is also
  reachable by sibling apps under its bare name, on the container port. Like an internal service it deploys in
  place, and its health is limited to `Docker`/`Tcp`/`None`. A **daemon** is a background process nothing connects to (a metrics agent,
  a log shipper, a queue worker): no domain, no published port, and **no `internalPort` at all** — the field is
  rejected on create/update and comes back `null`, because `internalPort` only ever answers "where do I aim at
  this", and nothing aims at a daemon. Health is limited to `Docker`/`None` (no port to probe) and defaults to
  `Docker`. The create-time rule across all kinds: default to the image's own HEALTHCHECK, and default to `Tcp`
  only where a port exists to probe (internal + direct). `Kind` is immutable after create.
  Runs nowhere until attached to an agent.
- **Agent** — a registered host; hashed per-agent enrollment token; status pending | connected | disconnected.
- **AppAgent** - the app-agent attachment; carries the per-agent running tag (may lag, causing tag drift) plus
  the last agent-reported runtime health (healthy | unhealthy | starting | stopped | unknown). No per-agent
  config overrides.
- **Deployment** — one rollout of a tag; ordered state pipeline; records failing agent on failure,
  `TriggeredBy` (operator email / `ci` / `system`) so its deploy events can name who shipped, and an optional
  release `title` + `description` (see the deploy pipeline for how they are normalized and inherited).
- **WebhookToken / Registry / User (`email` PK — usernames removed; login, the JWT `sub`, and the cookie
  identity are all the email, normalized lowercase and immutable in place; Admin | Operator; optional
  `firstName`/`lastName`; optional TOTP 2FA — `twoFactorEnabled` + encrypted `twoFactorSecret`) / RecoveryCode
  (hashed, single-use 2FA backup codes) / ServerSettings** (front-door domain singleton).
- **AuditEvent** — the system-of-record for a notable event (`kind`, `actor`, `title`, `message`, optional
  `app`/`agent`, optional trigger-supplied `subject`/`detail`, timestamp). `title`/`message` stay
  system-authored; `subject`/`detail` carry context the trigger provided (a deploy copies the release title and
  description there) rather than replacing them, which keeps the row scannable by kind. Everything worth
  remembering is raised once through the central `IEventPublisher`, which stamps an id and fans it out
  best-effort to every registered `IEventListener` (one failing never breaks the operation nor the other
  listeners): the `AuditLogListener` persists it — via its own scope, an isolated unit of work — as the audit
  log the **Activity** view reads newest-first (`GET /api/v1/audit`, open to any authenticated user), and the
  `NotificationListener` forwards it to channels. `actor` is a user email for a user action, `ci` for a webhook
  deploy, `agent:<name>` for a link event, or `system`. The `kind` catalog: deploy succeeded/failed, app
  created/updated/deleted/started/stopped/unhealthy, agent connected/disconnected/enrolled/removed, registry
  added/removed, volume added/removed, user created/deleted, 2FA enabled/disabled, server started.
  `ServerStarted` fires once at boot (skipped while the OpenAPI document is generated, since that host applies
  no migrations). A new listener (email, Slack, ...) is one class.
- **NotificationChannel** — an Admin-managed alert target (`Discord` | `Generic`; webhook URL stored encrypted,
  returned decrypted to Admins), fed by the `NotificationListener` — it forwards every `AuditEvent` kind above,
  each formatted per type (Discord colour-coded embeds with a per-event icon / Generic structured JSON) and
  POSTed **fire-and-forget** through a singleton background `NotificationDispatcher`, so a slow/down endpoint
  never blocks or fails the triggering operation. An event's `subject`/`detail` follow the message inside the
  Discord embed description (mentions are never resolved inside an embed, so CI-supplied text cannot ping a
  channel) and are two more keys on the Generic payload. App-unhealthy fires only on the transition into
  unhealthy; agent connect/disconnect fire on every link transition (no debounce), except a graceful
  control-plane shutdown suppresses its disconnect alerts (the agent-link handler observes
  `ApplicationStopping` and tears down quietly, so the control plane exits promptly instead of waiting out
  Kestrel's shutdown timeout) — a restart therefore alerts on reconnect, not on the way down. Per-channel event
  subscription (choosing which kinds a channel forwards) is not built yet.

## Security posture

- Control plane is the sole authority (DB, secrets, authz, business logic). Agents are low-trust: dial out,
  authenticate with a hashed enrollment token.
- Passwords PBKDF2-SHA256 (per-user salt, constant-time, enumeration-safe login). Short-lived JWT access +
  rotating single-use hashed refresh tokens. Webhook/enrollment tokens CSPRNG, stored hashed only.
- **First-run setup wizard** — with no accounts yet, the login page and an `[AllowAnonymous]` `/setup` page hand
  off to a one-time wizard where the operator picks the first admin's email/password (`POST
  /api/v1/setup`, gated to an empty user table inside a transaction; closes once any account exists). The
  config seed (`Auth:InitialAdmin`) is the opt-in headless alternative — a valid **required** email + password,
  or it fails fast at startup; blank by default so a fresh install lands on the wizard. No default credentials.
- **Optional TOTP two-factor** (RFC 6238, hand-rolled over the BCL; QR via QRCoder). Per-user opt-in from
  Settings; the shared secret is encrypted at rest, backup codes are stored hash-only (single-use), an Admin
  can reset a locked-out user. Login is two-step on both surfaces — the API returns a short-lived signed
  challenge token, the dashboard hands off via a separate short-lived `TwoFactorPending` cookie scheme.
- **Roles:** Operator = app lifecycle (create/deploy/rollback/env/logs/status, attach/detach apps to machines).
  Admin = host- or credential-bearing ops (volumes, registries, agent enroll/remove, users, set-domain). Gate any
  new host-reaching or credential-bearing endpoint behind Admin.
- Secrets (env values, registry passwords, notification URLs, JWT key) encrypted / kept in `keys/` beside the
  DB. **Back up the DB + the keys.** These are **encrypted at rest but viewable**: the list APIs return the
  decrypted value to any caller already authorized for the resource, masked-by-default with a reveal toggle
  (the shared `SecretField`, a non-`password` text input so password managers ignore it) in the UI. Registry
  passwords and channel URLs are Admin-only surfaces; env values are visible to any authenticated user
  (matching env access). The JWT key is never exposed.
- Front door serves **self-signed HTTPS by default** (Caddy `tls internal`); real domains get Let's Encrypt.
  Image tags grammar-validated; the agent keeps a validation backstop on the rendered compose (rejects
  `privileged`/host-net/long-form mounts/`driver_opts`/non-loopback ports/etc.).
- **Sensitive volume sources warn, they do not block.** A bind mount of a risky host path (`/var/run/docker.sock`,
  `/etc`, `/proc`, `/dev`, host binaries, ...) is allowed: `VolumeRisk` classifies the source and the reason rides
  on `VolumeResponse.warning`, so add *and* list carry it (derived on read, nothing persisted, pre-existing mounts
  classified too). The dashboard shows it live under the source field as you type and marks the saved row `risky`.
  Only two bind sources are still **rejected**, in the control plane *and* the agent backstop: the filesystem root
  and any path containing `..` (traversal would also defeat the classifier). The trade-off is deliberate: an Admin
  can now mount the Docker socket, which is root on that host, and Admin is already the host-bearing role.
- **Optional per-app basic auth** (web apps only, opt-in) gates the app's Caddy route behind an HTTP
  basic-auth prompt. The password is encrypted at rest (reveal-able to any authenticated caller, matching env
  access); the control plane hands the agent only a freshly computed bcrypt hash, so the plaintext never
  leaves it. Enabling, changing, or clearing the gate re-asserts the route immediately (no redeploy needed).
- **No one-click destruction in the dashboard** — every destructive UI action (remove / delete / detach /
  revoke / unset / reset-2FA / regenerate-codes) routes through the shared type-to-confirm `ConfirmDelete`
  modal: the danger button stays disabled until the operator types the item's name (`Title` overrides the
  heading for the odd non-`Verb Name?` cases). The REST API and CLI stay unguarded by design (automation
  dogfoods the API). Wire any new destructive UI control through `ConfirmDelete`.

## Conventions & how we work

- **Stack:** C# / .NET 10. ASP.NET Core minimal API (no MVC). Blazor Web App (Interactive Server) dashboard
  hosted in the control plane, consuming the core in-process (cookie auth; JWT/refresh for the API). EF Core +
  SQLite (Postgres-later via provider swap). gRPC bidi agent link, proto-first (h2c). Caddy proxy driven via
  its admin API. Agent shells out to `docker compose`. Planned CLI: Spectre.Console over an NSwag-generated
  client. Secrets via Data Protection.
- **Layering (one-way: adapters -> commands -> handlers -> services).** Only **adapters** (REST endpoints,
  webhook, Blazor components, the agent-link service) hold a sender and translate protocol -> command -> Send.
  **Handlers** are one per operation (API verb, UI action, *and* link event), each a complete use case; they
  never hold a sender or another handler. **Services** are machinery below handlers. Vertical slices under
  `Features/<Area>/`. Hand-rolled `ISender`/`IRequestHandler` seam in `Infrastructure/Messaging` — no mediator
  library. Typed domain exceptions map to `problem+json` via one `IExceptionHandler`.
- **Tests:** hermetic — fake every network/disk/process boundary with **hand-written `Fake*`** behind xUnit
  **state-holding fixtures**. **No mocking frameworks.** EF is tested against real **in-memory SQLite** (the
  one blessed non-faked boundary). `// Given`/`// When`/`// Then`, `Pascal_Snake_Case` names, the When-var
  named `result`, `Record.Exception` (not `Should.Throw`), Shouldly. Tests co-located beside `src/` (no
  `tests/` dir). No integration/e2e automation — that last mile is a manual smoke test on the real stack.
- **Code style:** expression-bodied one-line properties/members OK, methods block-bodied; no XML doc comments;
  no em-dashes; one domain type per file; no redundant named args.
- **OpenAPI:** code-first, emitted to `src/openapi.json` at build and committed; CI drift guard
  (`git diff --exit-code src/openapi.json`). operationIds `Area_Verb`, area tags, `ProblemDetails` errors,
  bearer default. Live logs stream as NDJSON.
- **Commits:** never add `Co-Authored-By` or any Claude attribution.
- **Working with the user:** **propose the approach and wait for an explicit go-ahead before writing code**,
  and **ask about every non-obvious choice** — discuss trade-offs first rather than making unilateral calls.
  Keep this file current as part of each change.

## Build / test / run

```
dotnet tool restore                       # dotnet-ef, verify.tool
dotnet run build.cs                        # Cake pipeline (add `--target <name>`, `--lint`)
dotnet build src/Luff.slnx -c Release      # builds + emits src/openapi.json
dotnet test src/Luff.slnx                  # the hermetic suite
cd eng/server && docker compose up -d --build     # run the real stack locally (CP + agent + Caddy)
```

## Layout

- `src/Luff.Server` — control plane: REST API, Blazor dashboard, deploy engine, agent-link listener,
  EF/SQLite persistence.
- `src/Luff.Agent` — the dial-out agent: `docker compose` runner, Caddy client, log streamer, compose
  validation backstop.
- `src/Luff.Protobuf` — gRPC `link.proto` + shared deploy-phase contracts.
- `src/Luff.Server.Tests`, `src/Luff.Agent.Tests`, `src/Luff.Testing` — hermetic tests + shared fakes.
- `src/openapi.json` — the committed REST contract.
- `eng/server` — the control-plane compose stack (`compose.yaml` + dev `compose.override.yaml` +
  `.env.example`), `install.sh`/`uninstall.sh`/`teardown.sh`; `eng/agent` — the agent stack (`compose.yaml`, `compose.frontdoor.yaml`,
  `.env.example`) and `agent-install.sh` (`--front-door` co-locates Caddy). Releases ship these as `luff-server-docker.tar.gz` and
  `luff-agent-docker.tar.gz`.
- `build.cs` — the single Cake build/CI/release pipeline.
