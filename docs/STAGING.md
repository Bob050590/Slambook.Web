# Open staging deployment

User choice: an open test URL. Target: one Render Docker web service and a separate managed PostgreSQL 17 database. No local accounts, answers, credentials or data are copied to hosting. Source is hosted at `https://github.com/Bob050590/Slambook.Web`; staging is `https://slambook-staging.onrender.com`. The user confirmed hosted registration works after the HTTPS forwarding fix. New public-beta safety work requires its own deployment and hosted verification; see [PUBLIC_BETA.md](PUBLIC_BETA.md).

## Files to push

`Dockerfile` builds Next.js standalone and the .NET API. One non-root staging container runs both processes; only Next.js is externally bound, while .NET listens on loopback. `deploy/start.mjs` applies migrations before serving, waits for the API and stops both processes if either fails. Render's assigned HTTPS URL supplies canonical metadata and the proxy's allowed origin. The proxy never trusts an arbitrary forwarded header to choose its allowed origin.

`render.yaml` declares the open web service, managed database, private-only database network access, and `/healthz` readiness. It requests free plans and disables automatic redeployment on every commit. Inspect existing resources and plan availability before applying the Blueprint; do not replace existing resources or upgrade plans blindly. Render may require account verification or a payment method even for free resources.

Push the source with `.gitignore` in place. Do not upload `.env`, `web/.env.local`, `api/Slambook.Api/appsettings.Development.json`, `.tools`, generated build directories, or credentials. `.dockerignore` also excludes them from the build context. Optional clean source export:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File deploy/package-source.ps1
```

This writes the ignored `artifacts/slambook-staging-source.zip`. The archive is source only, not a database backup or a Docker image. Push the whole source tree, including migrations, lockfiles and `deploy/start.mjs`, to a repository your Render account can access.

## Hosted deployment steps

1. Finish connecting Render and provide the new repository URL. Select that repository in a new Blueprint deployment using `render.yaml`.
2. Confirm the two resource names are unused (or choose unique names and update the database reference). Review free-plan eligibility, usage/spend limits and database expiry. No paid upgrade is preauthorized by this configuration.
3. The database's internal URL is injected as `DATABASE_URL`. The API parses escaped credentials correctly and requires TLS for that URL. No credentials belong in Git. `ConnectionStrings__Slambook` can instead supply a native Npgsql string for another host.
4. `RENDER_EXTERNAL_URL` sets `SLAMBOOK_PUBLIC_URL` at startup; for a custom domain set `SLAMBOOK_PUBLIC_URL` explicitly to its HTTPS origin. Never set the internal API URL to a public .NET endpoint: the API intentionally lives on `127.0.0.1:5100` in the same container.
5. Wait for migration/build/start to succeed and `/healthz` to report ready. Record the actual Render URL and deployment ID. A successful local build alone is not verification of this step.
6. Run the hosted smoke tests below against the real URL before inviting testers.

Cookie and CSRF settings use Secure cookies in Staging. A database-backed data-protection key ring preserves sessions across container replacement. Local development retains its existing default key provider. The new key table is added by the `PersistStagingKeys` migration. Database-stored key XML does not have application-level envelope encryption in this staging implementation: restrict database access and introduce managed key encryption before production use.

The single-container startup migration is intended for one-instance staging. For a production rollout, separate reviewed migrations into a release job, establish backups/restores and protect the data-protection keys with a managed encryption provider.

## Free-plan limitations

Render's documented free web services sleep after inactivity; free PostgreSQL expires after 30 days and has no managed backups. Only one free PostgreSQL database is permitted per workspace. Usage beyond included quotas can incur charges when a payment method is attached, so check spending controls. This setup is temporary staging, not durable production hosting. See [Render's current free-plan terms](https://render.com/docs/free).

Public-beta safety code adds reporting/moderation, browser blocking, quotas and configurable email confirmation/recovery. Deploy it and configure moderator IDs before treating reporting as operational. Account email remains unavailable until a verified sending domain and provider key are configured; staging keeps current sign-in behavior. Use test content while completing Phase 4; do not describe this as a public production launch. [PUBLIC_BETA.md](PUBLIC_BETA.md) lists limits, setup and remaining release gates.

## Verification checklist

### Hosted registration fix (2026-10-20)

The hosted `/api/v1/auth/csrf` endpoint returned HTTP 500. The internal HTTP hop from Next.js to ASP.NET did not preserve the public HTTPS scheme, conflicting with the required Secure antiforgery cookie. Next.js now generates `X-Forwarded-Proto` from the configured public origin, and ASP.NET processes that header only from its default trusted loopback proxy before authentication. Incoming browser forwarding headers are not copied. Secure cookies and CSRF validation remain enabled. After deploying this fix, verify CSRF returns 200 with a Secure cookie and repeat account creation on the hosted URL.

Local verification: all eight backend tests passed, including trusted/untrusted proxy coverage; frontend production build and typecheck passed; the Docker image built successfully. A browser test against the isolated HTTPS staging container registered an account, accessed the authenticated profile, checked Secure/HttpOnly/Strict session and CSRF cookies, and verified foreign-origin and missing-CSRF requests were rejected. These checks do not establish that Render has deployed the fix. Automatic deployments are disabled; use the web service's Manual Deploy action for the latest commit.

- HTTPS health, landing, account pages and static assets resolve.
- Register, publish, open the real link in a separate/incognito browser, submit anonymously/named, and inspect replies as the owner.
- A second account cannot read, edit, close or delete another owner's data.
- Cookies are HttpOnly, Secure and SameSite=Strict; same-origin mutations work through TLS termination; tokenless/foreign-origin mutations fail.
- Export a story card; confirm metadata and preview PNGs contain public book details only.
- Restart/redeploy the app: book/answers and session continue to work; close a book and confirm its public form/image become unavailable.
- Check logs for startup errors without exposing passwords, tokens or answers; do not share environment-variable dumps.
- Verify the deployment's current plan and record when the temporary database expires.

## Local production-mode rehearsal

`deploy/compose.staging-test.yaml` uses the built image, an isolated database and Caddy HTTPS on loopback port 4443. It does not expose a public URL. A generated ignored `.tools/staging-test.env` supplies a dedicated local password and native Npgsql connection string; it deliberately uses local non-TLS PostgreSQL inside the isolated test network. Browser QA ignores only the self-signed local HTTPS certificate. Do not turn off certificate validation for the hosted URL.

```powershell
docker build -t slambook-staging:local .
# The ignored .tools/staging-test.env must exist; do not reuse development credentials.
docker compose -p slambook-stage-check -f deploy/compose.staging-test.yaml up -d --wait --wait-timeout 240
```

Stop this rehearsal with the same Compose command followed by `stop`. Keep its named volumes if retaining fixtures; deleting them discards only the isolated rehearsal data. Startup validation and hosted smoke-test results are recorded separately so local checks cannot be mistaken for a deployment.

References: [Render Blueprints](https://render.com/docs/blueprint-spec), [Docker hosting](https://render.com/docs/docker), [ASP.NET key storage](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-storage-providers?view=aspnetcore-10.0).
