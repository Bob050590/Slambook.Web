# Development foundation and Phase 1 handoff

Historical Phase 0 record, October 18, 2026. The implementation has since advanced: see [PHASE_1_2.md](PHASE_1_2.md) for current setup, implemented authentication/persistence, and resolved decisions. The text below records the foundation handoff before that implementation. This milestone prepared the existing stack. It does not introduce authentication, a DbContext, business endpoints, or a new backend architecture. The original in-memory flow and isolated UX prototype continue to work.

## Local setup

Install Node as pinned in `.nvmrc` and the .NET SDK selected by `global.json`. The checkout used for verification has a private SDK installation at `.tools/dotnet`; this directory is ignored and is not a portable prerequisite. Other developers should install the SDK normally. On this machine, PowerShell can select it for the current terminal:

```powershell
$env:DOTNET_ROOT = "$PWD\.tools\dotnet"
$env:PATH = "$env:DOTNET_ROOT;" + $env:PATH
dotnet --version
```

Select Node 22 using your version manager before running npm. These PATH changes do not modify system installations. From the repository root:

```powershell
Copy-Item .env.example .env
# Edit .env and choose a local database password.
docker compose up -d --wait
dotnet tool restore
dotnet restore api/Slambook.Api --locked-mode
dotnet build api/Slambook.Api --no-restore --configuration Release
dotnet run --project api/Slambook.Api --launch-profile http
```

In a second terminal:

```powershell
cd web
npm ci
npm run typecheck
npm run build
npm run dev
```

Do not run build and dev concurrently against the same `.next` directory. API: `http://localhost:5100/health`; development OpenAPI JSON: `http://localhost:5100/openapi/v1.json`; frontend: `http://localhost:3000`; UX mock: `/prototype`. The API health endpoint is a process check, not database readiness.

PostgreSQL is exposed only on loopback port 5433, avoiding the usual local port 5432. Compose stores data in the `slambook_postgres-data` named volume. `docker compose stop` stops it without removing data; `docker compose down` removes the container/network and preserves the volume. Do not remove the volume unless intentionally discarding local data. Docker Desktop must run Linux containers.

The `.env` file configures Compose only. The API does not automatically load it. When persistence is implemented, copy `api/Slambook.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json` and match your local password, or supply `ConnectionStrings__Slambook` through the environment. The connection is deliberately not wired up yet. Keep real credentials out of tracked files. Neither prototype currently needs the API or database.

`web/package-lock.json` and `api/Slambook.Api/packages.lock.json` record package resolutions. CI uses locked installs and builds both applications. EF tooling is pinned in `.config/dotnet-tools.json`; no migration or schema has been created. EF/Npgsql packages are prepared for Phase 1 and currently unused.

## Decisions for implementation

These are development defaults for review before Phase 1, not implemented security or product guarantees.

| Topic | Working decision | Status |
| --- | --- | --- |
| Session topology | Same-origin browser boundary; Next forwards future production API calls. ASP.NET remains authoritative. Secure HttpOnly cookie sessions, CSRF protection for authenticated mutations; no browser localStorage tokens. | Proposed; no authentication code added. |
| Creator login | Start with ASP.NET Core Identity email/password and verified-email recovery using a chosen email provider; evaluate social login after beta. Guest answering never requires an account. | Proposed; provider and email delivery still to choose before implementation. |
| Module boundaries | Retain the approved single .NET deployable: Identity, Books, Responses, Safety. Capability-owned logic and explicit interfaces; no direct cross-module EF access. | Existing target architecture retained; no empty module infrastructure added. |
| Anonymous answers | Anonymous mode stores no display name. Named mode is self-reported, never verified identity. Avoid collecting identifying telemetry with anonymous answers. | Proposed production rule; current API behavior unchanged. |
| Questions | Initially free text, all required, 1–12 questions; stable IDs and bounded values. Reconcile 280-character UX answers with current 1000-character API limit before production integration. | Decision needed on final answer limit. |
| Publication | Drafts editable; published question versions immutable for existing responses. Closing disables new answers; reopening/version rules explicit before shipping. | Proposed. |
| Retention | Provide creator/book deletion and define cascading response deletion; no indefinite retention promise. Decide operational retention and backup expiry before beta. | Open; not assigned an arbitrary legal policy. |
| Audience | Gen Z use case; define eligible age, launch jurisdictions, abuse reporting and policy ownership before accepting real public answers. | Open product decision before beta. |
| Hosting | Develop with Next + .NET + PostgreSQL; staging must support same-origin routing, secrets, database backups and migrations. | Vendor choice open; no deployment performed. |

## Proposed production contracts

These routes/DTOs are a Phase 1–2 design sketch, not currently implemented routes. Existing `/api/slams` routes continue to use their original shapes. Version future .NET business contracts under `/api/v1`; avoid teaching demo fixtures to behave like authenticated sessions.

| Operation | Access | Contract sketch |
| --- | --- | --- |
| `POST /api/v1/books` | Creator session | `{title, questions:[{text,order}], theme}` → 201 `{id,status,questions:[{id,text,order}],...}`; owner taken from session, never client input. |
| `GET /api/v1/books` | Creator session | Paginated own-book summaries only; bounded cursor/page size. |
| `GET/PATCH /api/v1/books/{id}` | Owner | Private definition and draft editing with optimistic concurrency/version field. |
| `POST /api/v1/books/{id}/publish` | Owner | Assign collision-checked public slug and published version; return public URL. |
| `POST /api/v1/books/{id}/close` | Owner | Disable public writes; define public display policy explicitly. |
| `GET /api/v1/public/books/{slug}` | Guest | `{slug,creatorDisplayName,title,version,questions:[{id,text,required}]}`; no account identifiers or responses. |
| `POST /api/v1/public/books/{slug}/submissions` | Guest | `{version,identityMode,displayName?,answers:[{questionId,value}]}` plus idempotency key → 201 submission receipt; validate full question set atomically. |
| `GET /api/v1/books/{id}/responses` | Owner | Bounded paginated response summaries; separate detail endpoint with answers; no shared caching. |
| `DELETE /api/v1/books/{id}` | Owner | Defined cascading deletion semantics, including answers; audit without answer text. |

Use Problem Details (`application/problem+json`) with `type`, `title`, `status`, safe `detail`, `instance` and a trace identifier; validation adds field errors. Never expose stack traces or connection details. Use 400 invalid input, 401 no creator session, 404 missing/not-owned resource to avoid discovery, 409 stale version or closed book, 429 quota/rate limit. Client must preserve entered answers on recoverable errors. Final response pagination and retry guarantees must be specified with implementation tests.

Keep public/private DTOs separate. Server derives ownership, validates every question and limits request size. Book and response modules communicate through explicit application contracts; question IDs and published versions prevent positional answer corruption. Add PostgreSQL integration tests for those invariants when business behavior arrives, rather than tests for an empty skeleton.

## Validation record

Record runtime/build and database results in `IMPLEMENTATION_PLAN.md` as the checks complete. A successful CI configuration review is not a hosted CI run: this folder currently has no Git metadata or configured remote.

October 18 Docker retry: recovered Docker's WSL instance and let Docker Desktop complete its pending automatic update. Docker engine 29.8.2 and PostgreSQL 17.7 are running. Compose health, SQL connectivity, loopback port 5433 and a test row surviving a container restart all passed. The temporary test table was removed. An ignored `.env` was created with a generated local password; retain it to reconnect to this initialized volume. The health probe now checks TCP and permits 120 seconds for initial cluster creation. This verifies local database infrastructure, not application persistence or backup restoration.

References: [Microsoft OpenAPI package and setup](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview?view=aspnetcore-10.0), [Npgsql EF provider](https://www.npgsql.org/efcore/).
