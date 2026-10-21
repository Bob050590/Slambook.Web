# Slamy UX/UI design

Brand naming: **Slamy** is the application; **SlamBook** is the personalized book a user creates. Apply Slamy to logos, page titles, social previews, exported cards and account communications. Keep SlamBook for book-specific actions and descriptions.

Phase 0.5 · October 18, 2026 · Local interactive design prototype

## Purpose and boundaries

SlamBook brings the friendship book to the group chat: personal, playful, quick to answer and easy to share. Design for people arriving from Instagram, Snapchat and WhatsApp on a phone, often with little context. Prioritize a clear question, a welcoming tone and a short path to completion.

Open `/prototype` after starting the Next.js app. That design demo uses typed fixtures and React state only; it never calls a backend. Refresh resets edits and submissions. The demo dashboard has no authentication and contains sample or tab-local answers. Demo links open a fresh sample, not a published copy of edited questions. No production backend or authentication changes were part of Phase 0.5 itself. Subsequent Phase 1–2 work now backs `/create`, `/books` and `/s/[slug]` with .NET/PostgreSQL; the old Next.js in-memory API was retired. See [PHASE_1_2.md](PHASE_1_2.md) for current implementation behavior.

## Design system

### Color

| Token | Value | Usage |
| --- | --- | --- |
| Pink | `#FF4FA0` | Primary actions, bestie template, playful emphasis |
| Lavender | `#A78BFA` | Covers, story cards, avatars, real-talk template |
| Lime | `#C8FF52` | Stickers, highlights, response count, chaos template |
| Ink | `#24152F` | Text on all brand colors, button borders and focus rings |
| Paper | `#FFFDF7` | App background and inputs |
| White | `#FFFFFF` | Elevated panel surfaces |
| Muted | `#62546B` | Supporting copy on white/paper only |
| Border | `#796D80` | Input boundaries on white/paper |
| Error | `#9E1945` | Error text and border on `#FFF0F3` |

Use ink text on pink, lavender and lime. White text on these bright colors does not meet normal-text AA contrast. Target WCAG AA: 4.5:1 for normal text, 3:1 for large text and meaningful UI boundaries. Ink/brand pairings exceed 6:1; muted text is reserved for light neutral surfaces. Decorative pale panel borders need not communicate state: selected controls use ink borders plus text/ARIA state. Never rely on color alone for errors, selection or anonymity. Validate any new pairing before use.

### Typography and spacing

Use the existing local Arial/Helvetica/system sans-serif stack; no font download or dependency. Headings use heavy weight and tight tracking, with mobile H1 from 36px, desktop up to 77px, line height approximately 1.02. H2 is 24px, body 16px with 1.5–1.6 line height, supporting text 13px, and uppercase eyebrows 11px. Keep long copy at readable widths and allow names/questions to wrap. Never truncate answers in detail views.

Spacing scale: 4, 8, 12, 16, 20, 24, 32, 40, 48, 64px. Phone gutters are 20px, wider gutters 32px, shell maximum 1200px, forms maximum 740px. Controls have at least 44px targets (primary controls 48px), panels have 22px mobile/28px desktop padding, input radius 12px, button radius 14px and panel radius 24px. Borders and offset shadows create a scrapbook feel without external illustrations.

### Reusable components

| Component | Specification and behavior |
| --- | --- |
| Button | Primary pink with ink border/offset shadow; secondary paper; quiet text action. Native button semantics, visible focus, disabled/busy states and descriptive labels. No icon-only action without an accessible name. |
| Field | Associated label, 48px input, optional described hint, bounded value, native required validation. Public answer textarea has count and required status. Placeholder supplements the label. |
| Panel | Neutral rounded container; can compose form, response detail, empty state or success state. |
| Heading | Eyebrow, one H1 and optional supporting text. Focus moves to H1 on screen navigation. |
| Template tile | Whole tile is a button; symbol, title, description, question count and use action. Selection replaces draft questions and clears mock responses. |
| Question row | Stable local ID, editable prompt, move up/down and remove controls. First/last move controls and last-question removal are disabled. Maximum twelve questions, 250 characters per prompt. |
| Identity choice | Native radio group, anonymous by default. Named option reveals required display name up to 60 characters. Clearly describe names as self-reported. |
| Response row | Name or Anonymous, sample/demo timestamp, avatar and selected state. Native button with `aria-pressed`; detail appears beside/below list. |
| ResultCard | Story ratio 9:16, brand/title/question/one answer/footer. Respondent identity omitted. Export creates 1080×1920 PNG using browser canvas. Demo answers bounded to 280 characters to keep export legible. |
| Status | Polite live region for copy/export feedback; alert for errors; loading status and static skeletons; empty-state action with next step. |

CSS is scoped beneath `.ux-root` to preserve the existing prototype. Reusable primitives are in `web/components/prototype/ui.tsx`; the interaction controller is `Prototype.tsx`; fixtures and types are in `web/lib/prototype-data.ts`. Use existing React and browser APIs. Tailwind and animation/icon libraries are unnecessary for this design-validation phase.

## Journeys

### Creator

Landing → Make my SlamBook → onboarding name/title → template selection → question editor → preview public book → demo dashboard → copy link or design result card.

Keep the draft while moving between screens. Selecting a template replaces questions; editing questions clears replies to avoid showing answers under unrelated prompts. Add/remove/reorder is keyboard-operable. The preview has no publish operation: production publishing, account creation and ownership enforcement come later. In production, add authenticated save/publish and a dedicated share confirmation between preview and dashboard.

### Respondent

Shared public link → see creator/title/questions → choose anonymous or named → answer every question → sending feedback → success.

No guest registration. Make identity choice explicit before answering. Disable repeated submission while busy. The prototype simulates a short delay, stores answers in the current tab and shows success only after that local transition. Original working guest submissions remain on `/s/[slug]`. Production must independently validate, enforce closure rules and handle retries safely.

### Respondent to creator

Submission success → Make my own SlamBook → fresh name/title setup → choose template → edit → preview/share.

Success reassures before inviting creation. Keep the question style as inspiration but clear the previous creator identity, answers and responses. Do not copy anyone else's response content into the new book. In production, preserve the selected style through creator sign-in without demanding an account from respondents.

## Screen architecture

All eight screens are reachable from the labeled prototype navigation for design review. This navigation and state simulator are review tools, not proposed production navigation. In production use distinct URLs with browser back/forward and ownership-protected creator routes. Prototype screen navigation is state-based; `#answer` is supported as a fresh sample entry link only.

| Screen | Hierarchy and primary action | Supporting behavior |
| --- | --- | --- |
| Landing | Brand → “Your friends. Your lore. Your SlamBook.” → make CTA → example cover → three how-it-works cards | Secondary try-answer action and original working-flow link; cover is decorative sample content. |
| Onboarding | Step label → main-character heading → name and title fields → pick my vibe | Defaults make a sample easy to explore; disable continue for whitespace-only values; explain demo setup. |
| Template selection | Step label → three vivid style tiles → back | Bestie energy, Keep it real and Pure chaos; three questions each; warn that selection replaces draft. |
| Question editor | Step label → title → ordered question rows → add → preview | One to twelve questions, maximum 250 chars each; explicit move/remove buttons, no drag dependency; no persistence claim. |
| Public SlamBook | Creator/title → identity radio group → ordered required questions → send | Textareas, 280-char demo limit, no-name explanation, disabled sending state, local-only storage disclosure. Production API's current 1000-char limit is unchanged. |
| Submission success | Confirmation → playful celebration → create-own CTA | Keep style, clear identity and previous answers for conversion; secondary inspect-demo action is review-only. |
| Creator dashboard | Simulated access label → book summary/share action → count → response list → detail | Sample data identified; empty/loading/error simulator; selected answer detail; story-card entry. This is never a private-response security implementation. |
| Shareable result cards | Public-sharing explanation → 9:16 preview → answer chooser → explicit review checkbox → PNG download | Respondent name omitted; inspect text for personal details; upload manually in social apps; copy demo link with failure fallback. |

## Responsive and interaction rules

At 320–760px use a single column, natural page scroll, stacked cards and full available form width. At wider widths use paired hero/content columns, three template tiles and dashboard list/detail columns. Screen review navigation scrolls horizontally without stretching the document. Keep forms readable on desktop and tap targets generous on phones. The mobile public form drops the decorative aside. Respect browser zoom and text wrapping; avoid fixed-height text containers.

Use 150ms press/hover feedback, a subtle 220ms entry fade/6px rise, and ink focus rings. Honor `prefers-reduced-motion` by removing transitions and animations. No flashing, looping confetti or autoplay. Selection must be clear without motion.

| State | Design behavior | Prototype coverage |
| --- | --- | --- |
| Loading | Status text and non-distracting skeleton; preserve page identity | Dashboard/card simulator plus finite submit delay; “Finish loading preview” provides deterministic review. |
| Empty | Explain why and give a concrete next action | No replies → answer demo book. Editing or template replacement clears stale replies. |
| Error | Plain language, recovery action, retain entered content | Simulated response-load error → Try again; form errors announced; copy fallback displays selectable URL. |
| Validation | Field limits, required semantics and disabled incomplete actions | Blank/whitespace creator/title/prompts/answers cannot advance through primary actions; named mode requires name. |
| Busy | Progress copy, disable fields and duplicate action | Mock submit delay; navigation cancels pending transition. |
| Success | Reassurance and one next step | Confirmation, conversion CTA, live copy/download feedback. |
| Not found / closed | Explain link status without exposing private data; provide home/create action | Production requirement; original public route retains existing behavior. New mock route always opens a sample. |

Accessibility: semantic landmarks, skip link, heading hierarchy, explicit labels, native radios/checkboxes, visible focus, no hover-only actions, keyboard reorder controls, live status messages and reduced motion. Sample review navigation uses `aria-current`. Export is optional; the same content remains readable as HTML. Before production, verify with VoiceOver/TalkBack, keyboard, 200% zoom and narrow viewports.

## Sharing and privacy

Copy feedback explains that a demo link opens fresh fixtures and does not transfer edits. Clipboard denial shows the address for manual selection. Story-card download uses a browser-generated PNG and requires an explicit review checkbox; no social login or automatic posting. The card excludes respondent attribution but answer text can still identify someone, so the review instruction is essential. A respondent's anonymous choice must never be marketed as protection against identification from their own text.

Production work adds durable unique links, supported device-share behavior and fallback, platform-appropriate upload guidance, public-only server-rendered metadata and protected private responses. Do not advertise mock dashboard access as privacy or simulate a successful real publication.

## Validation and production handoff

Review checklist:

- Creator journey: customize name/title, select each template, add/remove/reorder, preview; confirm one/twelve question boundaries.
- Respondent journey: anonymous/named, blank and maximum values, busy feedback, success and local dashboard detail.
- Conversion: success CTA resets identity/replies and retains question inspiration.
- Dashboard: switch responses; inspect ready/loading/empty/error; retry and preview actions.
- Sharing: copy success/denial, fresh sample deep link, review checkbox, exported PNG contents and aspect ratio.
- Layout/accessibility: 320/390/768/1280px, long names/questions, keyboard focus/reorder, reduced motion and zoom.
- Regression: original create/answer routes and API handlers remain intact.

Run frontend type/build checks after implementation and record results in the task handoff. Browser, assistive-technology and social-upload checks require real interaction and must not be inferred from a passing build. No backend changes or authentication validation are expected here.

### Validation record — October 18, 2026

- Passed TypeScript `tsc --noEmit` and optimized Next.js production build using a temporary Node 22 runtime. Installed the existing dependency manifest and retained the resulting `web/package-lock.json`; no application dependency was added.
- Passed headless Chrome journeys for creation, named and anonymous responding, conversion, template selection, question editing/reordering, dashboard selection, state previews and retry. Confirmed no API requests from the mock route.
- Checked all eight screens at 320, 390, 768 and 1280px for document overflow; inspected mobile and desktop landing screenshots.
- Verified keyboard skip/focus/reordering, reduced-motion CSS, one/twelve question limits, refresh reset, clipboard feedback/fallback and PNG download dimensions of 1080×1920.
- Passed an original `/create` → `/s/[slug]` → answer submission regression against the existing in-memory API.
- Not yet verified: VoiceOver/TalkBack, real mobile device behavior, 200% browser zoom, and upload inside social apps. These remain design-review/production acceptance checks. Automated browser QA used temporary tooling outside the application, not a new project dependency.

After UX review, map components to real contracts in implementation phases 1–2, retaining server validation and ownership enforcement. Phase 3 rolls the approved visual system into production routes and verifies sharing/accessibility. Mock screen navigation, state simulator, seeded dashboard and local-only data behavior remain isolated under `/prototype`.
