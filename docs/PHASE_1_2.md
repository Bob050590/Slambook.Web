# Durable creator and respondent flow

Implemented October 18, 2026. This slice completes the core Phase 1 flow and the durable answering/private inbox portion of Phase 2 together, preserving create → share → answer during the move out of Next.js memory. The separate `/prototype` remains mock-only and unchanged.

## Implemented behavior

- `/register` and `/login`: ASP.NET Core Identity accounts with hashed passwords, unique emails, generic credential errors and five-attempt/15-minute lockout. Passwords require 12–128 characters with uppercase, lowercase and a digit. Registration signs the creator in. Email addresses are not verified yet; names and emails must not be treated as verified identities.
- `/create`: requires a creator session; creates a durable draft and optionally publishes it. A failed publish retains the saved draft for retry rather than creating another book.
- `/books`: owner-only book listing, draft editing, publishing, link copying, closure, paginated private replies and response deletion. Each page contains up to 20 items. Published questions cannot be edited; start a new book for another question set. Closed links return 404 and refuse new submissions; no reopen operation yet. In-flight submissions which read the book before closure may complete.
- `/s/[slug]`: guest public read and answering without an account; explicit anonymous/named mode. All answers are required, maximum 1000 characters each (preserving the original working flow; mock story cards still use their own 280-character limit). Anonymous mode discards a supplied display name. React renders text without HTML interpretation. Conversion CTA takes the respondent through creator sign-in/setup.
- Durable stable question IDs, book versions, timestamps, random collision-checked slugs, foreign keys, length/status constraints, uniqueness and atomic submission writes. Retry protection uses a client-generated UUID and canonical request hash: identical retries return the existing receipt; changed payloads with that key return 409. Concurrent identical retries create one submission. Refreshing or intentionally changing the payload starts a new browser retry identity; this is not respondent identity verification or comprehensive duplicate prevention.

The first migration is in `api/Slambook.Api/Migrations`. No `EnsureCreated`, startup auto-migration or production seed accounts are used. Existing in-memory books were ephemeral and are not migrated; their old links no longer resolve. The old `/api/slams` handlers and `web/lib/store.ts` were removed. There is one authoritative store now: PostgreSQL behind .NET. Browser-local mock state is confined to `/prototype`.

## Boundaries and request security

One .NET project contains Identity, Books and Responses modules. The shared EF context composes their persistence; each module owns its writes. Responses checks public book eligibility and ownership through `IPublicBooks` rather than querying Books' EF set. Public DTOs omit account IDs, email addresses, submission IDs and answer content.

Next.js `/api/v1/[...path]` is a thin same-origin proxy. It forwards only the required request headers and the backend's cookies; credentials are never stored in localStorage. `SLAMBOOK_API_URL` is a server-only setting, defaulting to `http://127.0.0.1:5100`. The proxy validates path segments and request Origin, bounds buffered bodies at 32 KiB and returns a safe 502 if .NET is unavailable. The API also bounds request bodies at 32 KiB.

Identity uses HttpOnly, SameSite=Strict session cookies with an eight-hour absolute lifetime. Cookies are Secure outside Development; development HTTP is supported locally. ASP.NET anti-forgery cookie/request tokens protect every mutation, including sign-in and guest submissions. `web/lib/api.ts` retrieves a current token before writes so identity transitions do not reuse stale tokens. Private and API responses use `Cache-Control: no-store`. Published public pages currently fetch data on the client; per-book social metadata is still Phase 3.

Basic backend limits allow 20 auth requests/minute and 60 submissions/minute per API-observed IP. Behind the current proxy those limits aggregate at the proxy address. Before public launch, implement trusted proxy/real-client partitioning and broader quotas/reporting; never trust a client-supplied forwarded IP without an explicit trusted-hop configuration. No cross-origin credential policy is enabled. Persist/protect ASP.NET data-protection keys for real deployment and ensure private API traffic stays inside the trusted network.

Problem Details handles application errors without answer content or secrets. EF sensitive-data logging is not enabled. API health remains `/health`; `/health/ready` checks database connectivity (not migration/schema compatibility). OpenAPI is Development-only.

## Setup

1. Use Node from `.nvmrc`, .NET from `global.json`, and a running Docker Desktop Linux engine.
2. Preserve an existing `.env`. For a fresh checkout, copy `.env.example` to `.env` and set a local password. Run `docker compose up -d --wait`.
3. Copy `api/Slambook.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json`; match the database/user/password/port in `.env`. Alternatively set `ConnectionStrings__Slambook`. The API does not parse Compose `.env` itself.
4. From the repository root, run:

```powershell
dotnet tool restore
dotnet restore api/Slambook.Api --locked-mode
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project api/Slambook.Api
dotnet run --project api/Slambook.Api --launch-profile http
```

5. In another terminal, `cd web`, `npm ci`, then `npm run dev`. Optional server configuration: copy `web/.env.example` to `web/.env.local` and change the internal API address.
6. Open `http://localhost:3000/register`, create your own local account, then create/share a book. No default accounts or passwords are shipped. Migrations and configuration have been applied to this machine's local development database; do not replace its generated `.env` password.

For the checkout-private SDK, use the session PATH instructions in FOUNDATION.md. Never run frontend build and dev concurrently. Stop the API before building the same Windows output configuration to avoid executable file locks.

## Verification

`api/Slambook.Api.Tests` uses xUnit and WebApplicationFactory with real PostgreSQL, not EF's in-memory provider. Set `SLAMBOOK_TEST_CONNECTION` to a **dedicated** test database (locally `slambook_tests`); tests apply migrations and generate unique fixture accounts/books. They do not drop databases or reset an existing schema. Do not point tests at development/production data. Repeated local runs retain fixtures in the dedicated database.

```powershell
$env:SLAMBOOK_TEST_CONNECTION = 'Host=localhost;Port=5433;Database=slambook_tests;Username=slambook;Password=YOUR_LOCAL_PASSWORD'
dotnet restore api/Slambook.Api.Tests --locked-mode
dotnet test api/Slambook.Api.Tests --no-restore --configuration Release
cd web
npm run typecheck
npm run build
```

CI provides a dedicated PostgreSQL service and runs the same backend integration tests plus frontend checks. CI configuration has been prepared locally; it has not run on a hosted repository yet.

Validated locally: three PostgreSQL integration tests covering CSRF, anonymous/other-owner rejection, input validation, immutable published questions, stale draft versions, public-field filtering, named/anonymous storage, sequential and concurrent retry deduplication, owner-only response deletion, closure, logout, login lockout and persisted accounts/books/answers across a new application host. Browser QA exercised register → create → publish → guest answer → owner inbox; draft save/edit/publish; named answers, deletion/closure, sign-out/in and conversion redirect. Browser checks verified HttpOnly/Strict cookies and proxy rejection of cross-origin and tokenless writes. No email was sent.

Final checks also passed TypeScript and optimized Next.js build, locked .NET restores, and EF's pending-model-change check (none). With the optimized frontend running, browser-created public books and private replies remained accessible after an actual API process restart. Account/create/dashboard pages had no document overflow at 320, 390, 768 and 1280px; all eight isolated mock screens remained interactive. Both frontend and API were left running locally, with PostgreSQL healthy. Screen-reader, physical-device and social-app upload checks remain pending.

## Remaining release work

Email confirmation, password recovery and a delivery provider are absent. Do not enable public signup as a finished account system yet. Whole-account/book deletion, retention/backup policy, comprehensive abuse controls, moderation, production deployment and data-protection key management remain pre-launch tasks. Subsequent Phase 3 work integrates real themes, templates, result cards and public social previews; see PHASE_3.md for current design/sharing behavior. Real-device, assistive-technology and social-app upload checks remain pending. No public deployment was performed.

Implementation references: [ASP.NET Core Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0), [ASP.NET anti-forgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).
