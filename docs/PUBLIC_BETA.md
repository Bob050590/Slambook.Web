# Public beta readiness

Public brand: **Slamy**. The personalized book is a **SlamBook**. Website branding, metadata, story cards, share messages and account emails use Slamy; internal project names, cookies, API routes and deployment resource names retain their existing identifiers.

This records implementation and operator actions separately. The user selected an **18+** audience and `bobby050590@gmail.com` for support on October 20, 2026. Age confirmation is self-attestation, not age verification. The existing Render service remains staging; do not convert it into production merely by changing its environment name.

## Implemented

- Public book reports and owner-only response reports with bounded reasons/details. Submitted content is copied into private moderation evidence; report evidence survives individual response deletion. Evidence and review decisions expire after 30 days during maintenance, and are removed sooner when the book is deleted.
- `/moderation` provides pending/resolved queues, pagination, evidence review and recorded decisions. Actions dismiss a report, close a book (including its public preview), or remove a reported response. Authorization uses an explicit server-side allowlist of account GUIDs; no account can grant itself moderator access. Concurrent decisions use optimistic concurrency and a database transaction.
- Owners can block a response's browser safety identifier when reporting. Old responses without an identifier cannot be blocked this way. This is browser blocking, not identification of an anonymous person; clearing cookies or changing browsers bypasses it. Identifiers never appear in public/creator response DTOs.
- Protected HttpOnly safety cookies replace the shared proxy IP as the per-visitor rate-limit partition. Per-process aggregate ceilings cap all API traffic at 1200 requests/minute and mutations at 200/minute. Per-visitor auth/submission limits are 20/60 per minute; report/creation/email limits are 5/10/3 per minute. Authenticated creation, reporting and email actions partition by account where appropriate. Rejections provide a safe message and Retry-After header for minute limits.
- PostgreSQL enforces persistent daily quotas in serialized transactions: five answers/browser/book/day, 1000 answers/book/day, 20 reports/reporter/day and 100 books/account. Retrying an already accepted submission does not consume another quota slot. Book closure is rechecked before saving an answer. New sessions can bypass browser-specific quotas, so aggregate/edge limits and moderation remain necessary.
- Owner-only permanent book deletion and password-confirmed account deletion remove associated answers, reports, blocks and queued emails. Password reset invalidates prior session cookies on their next authenticated request.
- Email confirmation and reset flows use ASP.NET Identity tokens with two-hour expiry. Confirmation/reset pages read tokens from URL fragments and remove them from the address bar. Tokens are not submitted in server URLs. Confirmation does not sign users in automatically. Reset requires a verified email and does not automatically sign in. Account-email requests use generic acknowledgements, a minimum response time, per-browser limits, and a persistent five-minute per-account cooldown.
- Account email is queued transactionally in PostgreSQL with a data-protected payload. The background worker sends via the Resend HTTPS API, uses provider idempotency keys, and retries unsuccessful delivery up to five times. Delivered/expired messages are removed. No SDK or frontend dependency was added. Maintenance runs approximately every 30 seconds while the service is awake.
- Production startup requires configured email, confirmed-email sign-in, moderator IDs, and persistent certificate-protected data-protection keys. Staging keeps existing login behavior while email is not configured. Existing creators can verify their email and confirm they are 18+ from Account settings; age confirmation is required before publishing.
- Privacy, community and terms pages describe actual behavior and link to support. They are an initial product policy draft; review operator identity, geographic audience, provider retention and the wording before broad launch.
- Security response headers prevent framing and MIME sniffing, suppress referrers, disable unused device permissions and advertise HTTPS transport. Account/moderation/prototype pages have noindex headers. Request-completion logs include method, status, duration and trace ID without URLs, answers, email addresses or tokens. `/api/v1/moderation/status` provides restricted report/email queue counts for operational checks.

## Configure moderation on staging

1. Deploy the tested commit using Render's **Manual Deploy → Deploy latest commit**. Staging startup applies the additive `PublicBetaSafety` migration. Existing accounts/books remain; older browser identities and age confirmations start empty.
2. Sign in to your own account and open **Account** in the footer. Copy its Account ID.
3. Add the Render environment variable `Safety__ModeratorIds` containing that exact GUID. Multiple IDs are comma-separated. Use only accounts you control; IDs are operator configuration, never accepted from registration requests.
4. Redeploy, sign in and open `/moderation`. Test a report from another browser, confirm a normal account gets HTTP 403, record a decision and check the affected public link/response.
5. Check the moderation queue daily and support inbox regularly. Reports are not monitored continuously. Document who reviews threats, appeals and urgent reports; do not promise a response time until coverage is established.

## Configure account email

The supplied Gmail address is a **support address**, not a verified sending domain. No messages are sent until credentials are configured. No provider account has been created and no domain purchased by this implementation.

1. Choose a domain you control and verify a transactional sending domain with Resend, including its required DNS records. See [domain setup](https://resend.com/docs/dashboard/domains/introduction).
2. Add these secrets/settings in Render, never in Git or chat:

   | Setting | Value |
   | --- | --- |
   | `Email__ApiKey` | A sending API key restricted to the sending domain |
   | `Email__From` | `Slamy <hello@your-verified-domain>` |
   | `SLAMBOOK_PUBLIC_URL` | The exact HTTPS site origin; the container supplies the Render origin by default |
   | `Identity__RequireConfirmedEmail` | `true` after delivery is tested; always required in Production |

3. Before enabling required verification on staging, configure delivery, sign in to an existing account, send a verification email, confirm it and test recovery. Check junk folders, token expiry/replay and old-session revocation. Existing unverified accounts must use the public resend form once required verification is enabled.
4. New registrations receive a verification message and stay signed out when confirmation is required. Support recovery must never reveal a reset link or manually grant access based solely on an email claim.
5. Monitor `/api/v1/moderation/status` for queued/retried messages and logs for provider status failures. The provider may accept a message that subsequently bounces; actual inbox delivery and bounce/domain monitoring remain operational checks. Configure provider limits/spending controls.

See [Resend's send endpoint](https://resend.com/docs/api-reference/emails/send-email), [ASP.NET confirmation/recovery](https://learn.microsoft.com/en-us/aspnet/core/blazor/security/account-confirmation-and-password-recovery?view=aspnetcore-10.0), and [OWASP recovery guidance](https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html).

## Production hosting and keys

- Provision a separate production web service and durable PostgreSQL database; retain staging separately. Review costs and spend alerts yourself before provisioning. The existing Blueprint is deliberately free staging and is not a production infrastructure declaration. Render free PostgreSQL expires after 30 days and has no backups: [free limits](https://render.com/docs/free), [backup options](https://render.com/docs/postgresql-backups).
- Use a custom HTTPS domain, set `SLAMBOOK_PUBLIC_URL` to it, verify cookies and social previews, and set `ASPNETCORE_ENVIRONMENT=Production` and `DataProtection__PersistToDatabase=true`.
- Supply a password-protected PKCS#12 certificate with a private RSA key through `DataProtection__CertificateBase64` and its password through `DataProtection__CertificatePassword`. Keep the certificate/private key and password in restricted secret storage, outside Git. Generate/retain the key in your managed operations environment. Back up that material securely separately from PostgreSQL; without it, database-stored keys cannot decrypt sessions, queued email or account tokens. Do not silently rotate/remove the decrypting certificate: plan rotation and old-key decryption first. This is application key encryption, separate from the HTTPS certificate managed by the host.
- Assign moderator account IDs belonging to verified production accounts. For bootstrap, seed a known moderator creator ID through a controlled administrative procedure before switching the production service on, or create the account in a private setup environment attached to the new production database, verify its email, record its ID, then disable that setup service. Do not connect public staging to the production database or reuse test accounts by copying staging data.
- Keep exactly one web instance initially: in-memory minute limits are per process. Before scaling, deploy shared/edge rate limiting and validate aggregate limits and maintenance behavior. No raw forwarded client-IP header is accepted as a trusted identity.
- Configure uptime alerts on `/healthz`, server-error/latency alerts, provider delivery alerts, database capacity/connection alerts and spend limits. Queue counts are authenticated and should never be exposed on the public health route. An external monitoring account has not been provisioned by this work.

## Reviewed release, backup, restore and rollback

Production startup does **not** automatically migrate. Use a separate reviewed release job with the production image and environment:

```sh
dotnet /app/api/Slambook.Api.dll --MigrateOnly=true
```

Review the generated SQL first (`dotnet ef migrations script --idempotent --project api/Slambook.Api --configuration Release` in a supported SDK environment). Back up production before schema changes. Run migrations once, verify schema/readiness, then release the app. Configure the hosting provider's release/pre-deploy job where supported. Do not apply destructive down-migrations to live data as a rollback shortcut.

Use managed backups/PITR plus a restricted encrypted logical export where appropriate. Set and document the actual retention period and region; then update the privacy notice with those facts. For a restore drill, restore a backup into a **new, isolated database**, use the matching application image and protected key material, disable outbound email, and verify books/answers and authorization. Do not point staging or a test command at production or overwrite a live database. Record backup timestamp, restore duration, recovered counts and acceptable data-loss window. Local container restart tests are not backup/restore evidence.

Application rollback: select the last known-good image/commit in Render, retaining the compatible expanded schema. This migration adds nullable account/submission fields and new tables; older code can ignore them. Rolling back also removes the new safety controls and must be treated as an incident mitigation, not a public-beta steady state. Recheck `/healthz`, account isolation and submission flow. A rollback or restore drill has not been run against production.

## Release gate and beta rollout

- [ ] Email domain/credentials configured; verification and reset delivered to real inboxes.
- [ ] Moderator assigned; public/private reports, decisions and appeals process exercised on the real site.
- [ ] Production database, domain, certificate/key backups, backup retention and monitoring configured.
- [ ] Isolated backup restore and application rollback demonstrated and recorded.
- [ ] Dependency audit, authorization/CSRF/quotas and fresh-browser journeys pass on the deployed production candidate.
- [ ] iOS/Android and Instagram/Snapchat/WhatsApp in-app browsers checked; keyboard, screen reader, narrow layout and story export reviewed.
- [ ] Policy drafts reviewed for operator identity/audience, and actual provider/backup retention recorded.
- [ ] Begin with a small invited 18+ group, monitor failures/reports daily, and expand after fixing observed issues.

External setup is outstanding until evidenced. Passing local tests or pushing a commit does not establish public-launch readiness.

## Verification record — October 20, 2026

- All **12** backend tests pass against dedicated PostgreSQL test storage, including owner isolation, CSRF, trusted HTTPS forwarding, persistence, report privacy, duplicate report concurrency, moderator authorization/actions, browser blocks, durable quotas, retry behavior, age confirmation, book/account deletion, close/answer concurrency, verification, token expiry/reuse, and session revocation after reset.
- Frontend production builds/type checks pass. The combined Linux Docker image builds and starts with the additive migration; schema readiness passes. npm audit reports zero known vulnerabilities and the API's transitive NuGet audit reports none from its configured sources.
- Browser checks against the isolated HTTPS rehearsal passed registration/age gating, publishing, anonymous answers, public and owner-only reports, browser blocking, ordinary-account denial of moderator access, email-disabled feedback and narrow policy pages. Browser verification caught and fixed a shared frontend bug parsing empty HTTP 202 report acknowledgements.
- After recreating the container with a test moderator allowlist, the same session remained valid. The moderator UI removed a reported response, closed the book, displayed two resolved decisions, and the public API returned 404 for that book. Account deletion signed the user out. Test moderator assignment was confined to the ignored local rehearsal configuration.
- An isolated PostgreSQL logical backup was restored to a new rehearsal database. Book/submission/report counts matched **2 / 1 / 3**. The restored database and temporary dump were removed after verification; the source database was preserved. This demonstrates a local restore procedure, not hosted production recovery or a production rollback drill.
- Real provider delivery, hosted moderation, production certificate configuration, paid infrastructure, external monitoring, physical/in-app browsers and policy review remain unverified. No production launch is claimed.
