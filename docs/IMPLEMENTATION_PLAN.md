# SlamBook implementation plan

Audit date: 2026-10-18. Current delivery: foundation, isolated Phase 0.5 prototype, core Phase 1–2 durable flow, and Phase 3 production design/sharing. See [PHASE_1_2.md](PHASE_1_2.md) for core contracts/setup and [PHASE_3.md](PHASE_3.md) for design/sharing validation. The inventory/findings below preserve the original audit; they are not a current feature-status list.

## 1. Current repository

The repository is a small interactive prototype, not yet the intended modular monolith. The browser talks to Next.js route handlers backed by process memory. The ASP.NET application is separate and unused by the frontend.

| Location | Implemented behavior |
| --- | --- |
| `web/app/page.tsx` | Landing page, product explanation, create CTA. |
| `web/app/create/page.tsx` | Creator name and title, five default editable questions, add questions up to twelve, submission/loading/error states; redirects to the public book. |
| `web/app/s/[slug]/page.tsx` | Fetches a book, renders free-text answers, optional display name, submits without registration, success screen with create CTA, clipboard share button. |
| `web/app/api/slams/route.ts` | POST creates a book; validates name/title/question types, lengths, and counts. |
| `web/app/api/slams/[slug]/route.ts` | GET returns public book fields only; responses are excluded. Missing books return 404. |
| `web/app/api/slams/[slug]/responses/route.ts` | POST validates answer count and nonempty strings, stores named or anonymous submissions, returns 201. An API caller must supply a string `name`, including an empty string for anonymity. |
| `web/lib/store.ts` | Global in-process Map; random seven-byte base64url share slugs; positional question/answer arrays. |
| `web/app/globals.css` | Plain CSS, pink palette, single-column constrained layout, responsive heading size, cards and buttons. |
| `api/Slambook.Api/Program.cs` | Minimal host, `/health`, development OpenAPI wiring. No business endpoints. |
| `api/Slambook.Api/Slambook.Api.csproj` | Targets `net10.0`; nullable and implicit usings enabled. |
| `web/package.json`, `web/tsconfig.json` | Next.js 15 / React 19 dependency ranges, TypeScript strict mode; dev/build/start scripts. |
| `README.md` | Prototype startup instructions and explicit storage/security limitations. |

## 2. Feature gaps

| Product requirement | Status and missing work |
| --- | --- |
| Personalized books | Partial: editable text questions and title. No remove/reorder, saved drafts, themes, edit/close/delete lifecycle, or creator ownership. |
| Unique share links | Prototype exists. No durable resolution, collision retry, link revocation, canonical URL configuration, preview metadata, or share feedback/fallback. |
| Instagram, Snapchat, WhatsApp sharing | Clipboard only. Add device sharing and platform-appropriate copy/share flows; do not assume every platform supports direct web posting. |
| Guest named/anonymous answers | Prototype exists. No durable submissions, explicit identity mode, stable question IDs, duplicate-retry protection, or abuse controls. Names are self-reported, not verified identity. |
| Private creator responses | Missing entirely. No registration/login, sessions, ownership checks, dashboard, response list/detail, or pagination. Public GET correctly omits answers today. |
| Respondent-to-creator loop | Basic post-submit create CTA exists; no context-preserving onboarding or conversion measurement. |
| Requested visual design | Partial pink styling. Tailwind is not installed; lavender/lime tokens, motion, playful interactions, consistent state styling, and accessibility work are absent. |
| PostgreSQL / EF Core | Missing packages, DbContext, entities/configuration, migrations, connection configuration, and database startup tooling. |
| Modular monolith | Missing domain modules, module contracts, persistence ownership, application services, and boundary checks. |
| Delivery readiness | No tests, CI, dependency lockfile, environment example, container setup, deployment configuration, or operational documentation found. |

## 3. Architectural findings, ordered by priority

1. **P0 — No creator identity or ownership.** There is no safe way to identify who may read answers. Introduce authentication and enforce ownership in every private API operation before adding response retrieval. A public slug must never grant dashboard access.
2. **P0 — Volatile and unbounded storage.** `web/lib/store.ts` loses all data on restart; separate processes do not share its Map. Books and responses have no capacity bounds or retention. Move authoritative writes to PostgreSQL through .NET before public use.
3. **P0 — Public writes lack abuse protection.** Field checks exist, but not request body limits, rate limits, submission quotas, reporting, or deletion controls. Configure these before enabling public traffic and avoid logging answer content.
4. **P1 — Two backend paths without an integration boundary.** Business logic lives in Next route handlers while .NET is only a skeleton. Keep one authoritative .NET implementation. Next may proxy through a thin same-origin backend-for-frontend, but must not retain a second business store or duplicate rules.
5. **P1 — API skeleton has likely unresolved OpenAPI extensions.** `AddOpenApi` and `MapOpenApi` are called without a `Microsoft.AspNetCore.OpenApi` package reference in the project. Confirm with the .NET 10 SDK and either add the required reference or remove the unused wiring during foundation work.
6. **P1 — Answers depend on mutable array position.** There are no question IDs, submission IDs, timestamps, book status, or version semantics. Editing questions later could misattribute historical answers. Introduce stable IDs and snapshot/version published questions before enabling edits.
7. **P1 — Fragile client states.** The answer page displays both an error and an indefinite loading message on failed initial fetch; requests are not cancelled on navigation. Submission errors discard API detail. Clipboard errors and success have no feedback. POST retries can duplicate responses.
8. **P1 — Reproducibility and verification gaps.** No lockfile, runtime pins, build checks, tests, or CI. No `.git` directory was found, so a Git diff/history audit was unavailable. A `Microsoft/Windows/PowerShell/ModuleAnalysisCache` file appears unrelated to product source; review and exclude generated artifacts in a later cleanup.
9. **P2 — Presentation and maintainability debt.** Components and routes are compressed into long lines, types are repeated, and styling is global plain CSS. Labels lack programmatic input associations; forms lack native submit semantics, dedicated focus/error treatment, and reduced-motion support. Establish small components and shared contracts without introducing unnecessary frameworks.

## 4. Proposed target architecture

Use one ASP.NET Core .NET 10 deployable with PostgreSQL and EF Core, plus the Next.js frontend. Organize the API by business capability, initially within a single project if practical:

- **Identity:** creator accounts, sessions, current-user access, recovery and account deletion.
- **Books:** creator-owned books, questions, drafts/publication, themes and public links.
- **Responses:** guest submissions, answer validation, private lists/details, deletion and submission retry handling.
- **Safety:** rate limiting, reports and moderation controls. Start as a small explicit capability; expand only as needed.

Give modules internal implementation boundaries and explicit interfaces/contracts. Prevent direct access to another module's EF sets; use application interfaces for cross-module checks. One database and an initial shared DbContext are reasonable if entity configuration and writes have clear module ownership. Add boundary tests as the structure grows; avoid microservices and generic repository infrastructure for this scope.

Proposed data: Creator, Book (owner/status/slug/theme/timestamps), Question (stable ID/order/required/type/version), Submission (book/version/identity mode/optional display name/timestamp/idempotency key), and Answer (submission/question/value). Use database constraints, a unique slug index with collision retry, foreign keys, bounded text, and atomic submission writes. Preserve published question meaning through snapshots or immutable versions.

Proposed API contracts: authenticated book CRUD/publish/close and private response list/detail; anonymous public book GET and submission POST. Use separate public/private DTOs, consistent validation errors, pagination, and explicit 400/401/403-or-404/404/409/429 behavior. Public DTOs never contain submissions or creator account details. Keep private responses out of shared caches.

Choose a documented session/deployment model in phase 0. Prefer a same-origin browser boundary with secure HttpOnly cookies; include CSRF protection for cookie-authenticated mutations. If using cross-origin access, explicitly configure allowed origins and credentials. Keep secrets server-side and distinguish the public share origin from internal API addresses.

## 5. Phased delivery

Phases are ordered by dependency, with acceptance gates rather than speculative dates. Do not expose the current prototype publicly while foundations are incomplete.

### Phase 0 — Reproducible foundation and decisions

- Record decisions for creator login method, session topology, anonymous-name semantics, required questions, publication edits, retention, age/audience policy, and deployment target.
- Establish compatible Node and .NET 10 SDK pins, committed dependency lockfile, environment examples, ignore rules, and local PostgreSQL tooling.
- Resolve and verify the OpenAPI skeleton; add EF Core/PostgreSQL dependencies and module structure.
- Document DTOs, module boundaries, error format, and local startup; add frontend build/type checks and backend build checks to CI.

**Gate:** clean checkout restores/builds both applications with documented supported runtimes; local database starts; architecture decisions and contracts are reviewable. No business behavior migration yet.

**Progress — October 18, 2026:** foundation files are implemented: Node/.NET pins, dependency lockfiles, EF tool manifest and packages, missing OpenAPI package reference, local PostgreSQL Compose/environment examples, deterministic API launch profile and frontend/backend CI workflow. [FOUNDATION.md](FOUNDATION.md) documents startup, unchanged module architecture, proposed session/login decisions, contracts and remaining product decisions. Authentication and business endpoints are not implemented in this milestone.

**Verification:** .NET 10.0.402 installed privately in the ignored `.tools/dotnet` directory; locked restore, Release build (zero warnings/errors), EF tool restore, API health and development OpenAPI checks pass. Frontend type checking and optimized build pass. Docker retry on October 18 succeeded after WSL recovery and Docker Desktop's pending automatic update: engine 29.8.2, PostgreSQL 17.7 healthy on `127.0.0.1:5433`. SQL write/read across a container restart passed; the test table was removed. Added a 120-second initialization grace period and a TCP health probe to Compose after observing slow first initialization. The database startup blocker is resolved. The CI file is prepared but has not run on GitHub. Pre-Phase-1 product/security decisions in FOUNDATION.md remain for review; no application persistence or authentication has been implemented.

### Phase 0.5 — UX/UI Design and Interactive Prototype

**Purpose:** validate the mobile experience before production integration. This frontend-only track can proceed independently of the database and authentication work in Phase 0. No backend architecture or authentication changes are included.

- Define and document hot pink `#FF4FA0`, lavender `#A78BFA`, electric lime `#C8FF52`, contrast-safe text pairings, typography, spacing, reusable controls, and interaction states in [UX_DESIGN.md](UX_DESIGN.md).
- Map creator, guest respondent, and respondent-to-creator journeys across landing, onboarding, template selection, question editing, public answering, submission success, creator dashboard, and shareable result cards.
- Implement `/prototype` with reusable React components and typed mock fixtures. Use tab-local React state; no production API requests, accounts, analytics, or durable storage. Label simulated dashboard access and reset behavior clearly.
- Support template selection, bounded question add/remove/reorder, named/anonymous answers, mock submission, local response inspection, conversion onboarding, and reviewed PNG story-card export.
- Provide responsive layouts, semantic forms, visible focus, reduced motion, validation feedback, loading/empty/error previews, and sharing fallback feedback. Check narrow viewports, long content and keyboard flow.
- Preserve `/create`, `/s/[slug]`, existing Next API handlers and the .NET skeleton. Add an entry link from the existing landing page. Use existing React and CSS; defer Tailwind setup until production styling integration is justified.

**Delivered artifacts:** `docs/UX_DESIGN.md`, `/prototype`, shared components in `web/components/prototype`, typed data in `web/lib/prototype-data.ts`, and scoped CSS. No production dependencies added. Mock links open a fresh sample; draft edits are not remotely shared. The dashboard is a design simulation, not private storage.

**Gate:** all three journeys are clickable; all eight screens are reviewable; question edits and mock submissions behave consistently; mock state resets on refresh; state previews and PNG export can be reviewed; existing create/answer endpoints are unchanged. Complete frontend type/build checks and record any browser verification limits. This gate is UX validation, not authorization or launch readiness.

**Production handoff:** Phase 1 replaces book fixtures with authenticated, durable book operations; Phase 2 integrates durable answers and the authorized dashboard. Keep mock components behind `/prototype` until those integrations are tested. Phase 3 applies the reviewed design to production routes and completes real sharing, metadata, and accessibility checks. Never reuse demo access as an authentication mechanism.

### Phase 1 — Creator identity and durable books

**Implemented locally — October 18, 2026:** Identity registration/login/logout and cookie sessions; same-origin proxy and CSRF protection; PostgreSQL entities/migration; owner-only create/list/detail/draft edit/publish/close; stable question IDs, optimistic versions, unique share slugs and immutable published prompts; authenticated creation and creator book UI. Original in-memory handlers/store are removed. PostgreSQL integration tests cover owner isolation, validation, version conflicts, public DTO filtering and application restart durability. Phase 1's core gate passes locally. Email verification/recovery and an email provider remain explicit pre-launch account-system gaps; emails are not verified. No public deployment.

- Implement creator authentication, session lifecycle, server-side ownership checks, and authenticated book creation/list/detail.
- Add EF migrations and book/question constraints, stable IDs, unique share slugs, publication/closure rules and question-version policy.
- Integrate create and public-read flows with the .NET API through the chosen boundary. Remove corresponding Map-backed handlers once replaced; do not dual-write.
- Add integration tests against PostgreSQL for persistence, validation, ownership isolation, slug uniqueness and public DTO filtering.

**Gate:** a creator can create a book, restart services and still resolve its published link; another creator cannot read or change its private data. Draft/closed books obey the documented public-read policy.

### Phase 2 — Durable guest answers and private dashboard

**Core implemented with Phase 1 — October 18, 2026:** durable named/anonymous guest submissions, stable question mapping, transactionally saved answer sets, UUID retry keys with sequential/concurrent duplicate protection, a paginated owner-only inbox and response deletion, public closed/missing-link errors and respondent-to-creator CTA. Input/closure checks and no-store private responses are enforced on the server. Dashboard shows answer details inline instead of requiring a separate detail request. Three real-PostgreSQL integration tests and browser journeys pass. Further retention/account/book deletion and comprehensive abuse controls remain Phase 4 work. Production visual/templates/result-card integration remains Phase 3; the mock demo stays isolated.

- Implement anonymous/named submissions without guest accounts, explicit limits, stable answer mapping, atomic writes and idempotent retry handling.
- Validate book state/version and question membership server-side; reject incomplete/oversized/mismatched submissions.
- Add authenticated creator dashboard with paginated response summaries, answer detail, empty/loading/error states and deletion.
- Replace remaining in-memory submission handling and remove `store.ts` when unused. Treat existing prototype data as ephemeral; offer no implied migration guarantee.
- Preserve the success-screen create CTA and implement clear retry and not-found/closed-link experiences.

**Gate:** guest submits from a fresh browser without registering; only the owner can retrieve persisted answers; anonymous submissions contain no submitted name; a retried request does not create duplicate records. End-to-end tests cover create → share → answer → private read → create CTA.

### Phase 3 — Production design integration and sharing

**Core implemented locally — October 18, 2026:** reviewed styling covers working landing/account/create/dashboard/public/success routes. Real templates, keyboard question reordering and three persisted themes integrate with .NET validation and an additive EF migration. Native share/copy/WhatsApp flows, reviewed browser-only story-card exports, public-only social metadata and preview PNGs are implemented. Conversion preserves the selected vibe through registration. No frontend packages added. Four PostgreSQL tests and Phase 3 browser journeys pass; physical-device, assistive-technology and actual social-app upload checks remain open. See [PHASE_3.md](PHASE_3.md). Next work is Phase 4 safety/operations and pre-launch email/account gaps.

- Integrate the reviewed Phase 0.5 design system into production routes. Decide whether Tailwind adds enough value to justify installation; preserve the tokens and avoid duplicating styles.
- Reuse the Phase 0.5 components and connect question editing, customization, validation and responsive layouts to production contracts and permissions.
- Add restrained motion, tactile interactions, reduced-motion support, semantic forms, associated labels, keyboard focus and screen-reader status updates.
- Add copy confirmation/failure fallback, native device sharing where supported, WhatsApp sharing, and copy/share assets suitable for Instagram and Snapchat.
- Render per-book social metadata server-side without exposing private answers. Keep dashboard pages private and uncached.

**Gate:** primary flows work at narrow mobile widths and desktop, with keyboard and screen reader checks; reduced-motion preferences work; clipboard-denied and unsupported-share cases remain usable; previews contain only public book information.

### Phase 4 — Public beta safety and operations

**Implementation — October 20, 2026:** public-book and owner-only answer reporting, moderator allowlist/queue/actions, browser blocking, persistent quotas, fairer visitor/account rate limits with aggregate ceilings, account/book deletion, 18+ confirmation, policy/support pages, transactional email confirmation/recovery, two-hour tokens, session revocation, security headers, private queue status and production startup/key/migration safeguards are implemented. Staging registration is working after the HTTPS forwarding fix. See [PUBLIC_BETA.md](PUBLIC_BETA.md) for exact behavior, limits, verification and operator setup. No email provider/domain is configured yet; staging preserves its existing sign-in behavior. Production hosting, verified sending domain, moderator assignment, backups/restore/rollback drills, monitoring, policy review and real-device beta checks are still required. This phase is **not launch-complete**.

- Enforce server/edge body limits, rate limits and quotas for creation and guest submission; add report handling, creator closure/deletion and an operational moderation workflow.
- Publish accurate anonymity/privacy explanations and retention rules; implement account/book deletion and log redaction. Review intended audience and policy requirements before launch.
- Configure HTTPS, secrets, explicit origins, health/readiness checks including database readiness, structured redacted logs, metrics and alerting.
- Establish reviewed migration deployment, backups with a restore drill, rollback procedure and staging environment.
- Exercise authorization, malicious payloads, request floods, duplicate submissions, database failure, browser failures and expected beta load. Run dependency/security checks.

**Gate:** staging passes the complete user journey and privacy/abuse tests; restore and rollback procedures are demonstrated; no anonymous endpoint exposes private submissions; public launch has documented operational ownership.

### Phase 5 — Measured growth after beta

- Measure privacy-conscious funnel events: book creation, share action, successful submission and post-submit creation; never include answer text in analytics.
- Improve templates/themes and onboarding using observed drop-off; add notifications or richer question types only when justified.
- Evolve module boundaries and indexes based on measured usage. Defer feeds, chat, microservices, complex gamification and automatic platform posting from the initial scope.

**Gate:** agreed product metrics and user feedback justify each expansion, with regression coverage for anonymity and owner isolation.

## 6. Original audit verification and limits

This audit inspected all discovered application source/configuration files and README. No AGENTS.md was found in the repository or its immediate parent. The docs directory was empty before this plan. No dependency installation, application build, runtime interaction, or automated tests were performed; findings describe source behavior rather than a verified running deployment.

The installed SDK reported .NET `6.0.101` and Node `v16.16.0`, so the requested .NET 10 backend and declared Next.js 15 frontend cannot be validated with the observed runtimes as-is. Resolve runtime compatibility in phase 0. The OpenAPI issue remains a source-level finding until a supported build is run.

The original audit changed documentation only. Phase 0.5 added the isolated mock prototype; Phases 1–2 implemented the durable authenticated flow; Phase 3 integrated working design/sharing. Next work is Phase 4 safety/operations, the pre-launch identity gaps, and remaining physical-device/accessibility/social-app validation. See UX_DESIGN.md, PHASE_1_2.md and PHASE_3.md for the delivery records.

Phase 0.5 verification passed frontend type checking, an optimized build, browser journeys and original-flow regression with a temporary Node 22 runtime. A lockfile now records the existing frontend dependencies. All eight mock screens were checked at four viewport widths; keyboard, reduced-motion, state previews, refresh reset and story-card export checks passed. Assistive-technology, real-device and social-app upload checks remain pending; see [UX_DESIGN.md](UX_DESIGN.md#validation-record--october-18-2026).

