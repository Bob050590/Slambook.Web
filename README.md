# Slamy

Slamy is a mobile-first social application where people create and share personalized SlamBooks. Built with Next.js/React/TypeScript, ASP.NET Core .NET 10, EF Core and PostgreSQL.

## Run locally

Use the Node version in `.nvmrc` and .NET SDK in `global.json`. Start Docker Desktop with Linux containers.

1. For a fresh checkout, copy `.env.example` to `.env` and choose a local database password. Preserve existing `.env` files: their credentials belong to the initialized volume.
2. Run `docker compose up -d --wait`.
3. Copy `api/Slambook.Api/appsettings.Development.example.json` to the ignored `appsettings.Development.json`. Match the database password/port to `.env`, or set `ConnectionStrings__Slambook` through the environment.
4. From the repository root:

```powershell
dotnet tool restore
dotnet restore api/Slambook.Api --locked-mode
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project api/Slambook.Api
dotnet run --project api/Slambook.Api --launch-profile http
```

In a second terminal:

```bash
cd web
npm ci
npm run dev
```

Open http://localhost:3000/register to create your own local creator account. Create or save a book at `/create`; publish and copy its `/s/...` link from `/books`. Friends answer without registering; sign in to `/books` to read their replies privately. Drafts can be edited; published questions are locked. Closing a book disables its public link. Books, accounts and answers survive restarts.

The API listens on http://localhost:5100. `/health` checks the process; `/health/ready` checks database connectivity; `/openapi/v1.json` is available in Development. Next.js proxies browser `/api/v1` requests to .NET. `web/.env.example` documents the optional internal API URL. PostgreSQL listens on loopback port 5433. The core and theme migrations have already been applied on this machine.

## Interactive UX demo

The working app now includes the reviewed mobile design, real templates and saved themes, native/copy/WhatsApp sharing, public social previews, and reviewed story-card downloads from the private inbox. See [Phase 3](docs/PHASE_3.md). Set `SLAMBOOK_PUBLIC_URL` to the real HTTPS origin before deploying; localhost URLs are not public social links.

http://localhost:3000/prototype remains a separate eight-screen design demo with mock data, themes and story-card downloads. It makes no backend requests and resets on refresh. Mock dashboard access is not authenticated. The production routes above now use the .NET API; old in-memory `/api/slams` routes were retired and ephemeral links were not migrated.

## Checks and documentation

`npm run typecheck` and `npm run build` run frontend checks. Stop dev before building the same frontend directory. Backend tests require a dedicated PostgreSQL database via `SLAMBOOK_TEST_CONNECTION`; run `dotnet test api/Slambook.Api.Tests --configuration Release`. CI provisions its own test database.

- [Implementation plan](docs/IMPLEMENTATION_PLAN.md)
- [Implemented flow, security choices, setup and test instructions](docs/PHASE_1_2.md)
- [Production design, sharing and previews](docs/PHASE_3.md)
- [UX design system and journeys](docs/UX_DESIGN.md)
- [Foundation decisions and checkout-local SDK setup](docs/FOUNDATION.md)
- [Public beta safety, email and production setup](docs/PUBLIC_BETA.md)
- [Render staging deployment](docs/STAGING.md)

## Release status

The application is deployed to Render staging. Reporting/moderation, browser blocking, quotas, account/book deletion, 18+ confirmations, policy pages and configurable email verification/recovery are implemented. Configure `Safety__ModeratorIds` to operate the moderation queue. Email delivery is not configured yet, so staging retains existing sign-in behavior. Production startup requires verified-email sign-in, email credentials, moderator IDs and certificate-protected persistent keys. Production hosting, real email delivery, monitoring, policy review and backup/restore/rollback drills remain release gates; see [PUBLIC_BETA.md](docs/PUBLIC_BETA.md). This is not yet a broad public launch.
