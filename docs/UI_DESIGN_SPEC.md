# UI design specification (binding)

Status: stored in Phase 2 (schema and planning only; **no frontend code was written**). Implemented
in Phase 8. This is the approved design source of truth supplied with the Phase 2 amendment on
2026-12-12. The numbered text between the delimiters is reproduced verbatim; do not edit it without
recording the change in `docs/ASSUMPTIONS.md` and updating the Phase 8 plan in
`docs/IMPLEMENTATION_AUDIT.md`.

Exported Stitch screens live in `design/stitch/` (see `design/stitch/README.md` for the file
naming contract). Where a Stitch screen conflicts with a security, data, or honesty rule, the main
specification wins and the deviation is recorded in `docs/ASSUMPTIONS.md`.

--- BEGIN UI SPEC (verbatim) ---

1. Source of truth and priority
- The screens exported from Google Stitch in design/stitch/ are the visual source of truth for layout, spacing, hierarchy, and component look, in both themes. Reproduce them faithfully (pixel-close at 1440x1024, responsive below that).
- If a Stitch screen conflicts with a security, data, or honesty rule in the main specification (demo data, fake progress, implied automatic acquisition, AI shown as a source of verified facts), the main specification wins and the UI shows real backend data instead. Record each deviation in docs/ASSUMPTIONS.md.
- The Stitch design replaces the earlier "deep navy" palette note in the main prompt.
- Stitch screens contain illustrative data. NEVER hardcode it. Every table, chart, counter, status, and feed item reads the real API (TanStack Query) with loading, empty, error, partial, offline, and retry states.

2. Themes and design tokens
Two themes are required and BOTH are implemented in Phase 8: the original Dark theme (default) and a Clinical / Slate Light theme. Both are built from the same semantic tokens (bg, surface, surface-2, border, text, muted, accent, sidebar, status colors) as CSS variables / Tailwind theme. Components NEVER contain hardcoded hex values. A theme toggle in the account menu persists the choice per user (default: dark) and applies without a page reload. Light mode changes only colors, backgrounds, borders, shadows, and text colors: layouts, components, content, navigation, and dimensions are identical to dark mode.

Dark theme (default):
- background #111111, surface-1 #1A1A1A, surface-2 #222222, border #333333, text #FFFFFF, muted text #A3A3A3, accent red #C8102E (hover slightly darker, focus ring red + white offset).
- Balance approx. 60% black, 30% red, 10% white. Red is for primary actions, active navigation, critical findings, and important indicators only.

Clinical / Slate Light theme:
- background #E9EDF0, cards/surfaces #FFFFFF, primary text #202A32, secondary/muted text #526779, accent "Evidence Red" #B42332 (different from the dark red on purpose), sidebar background #202A32 (the sidebar stays dark in light mode, with light text and icons), borders #D8E0E6.
- Hover, pressed, and focus variants are derived from these. Focus ring uses Evidence Red with a white offset.
- Check red on the dark #202A32 sidebar: if the red active-item indicator or any red text fails contrast there, keep a red indicator bar but render the item label and icon in white.

Forbidden in both themes: blue, navy, cyan, purple, pink, unrelated gradients, glow effects, glassmorphism, decorative cyber graphics, emoji icons. (Standard browser/system focus outlines must be replaced by the red focus ring.)

Status and severity colors (muted, used only for status/severity, never relying on color alone: always pair with an icon or text label):
- Dark: Critical #C8102E; High #D9640F; Medium #C99A06; Low #A3A3A3 with a border; Success/Completed #2E9E5B; Running white/gray with an animated indicator (no blue); Failed red outline; Pending gray.
- Light (darkened for contrast on white): Critical #B42332; High #B45309; Medium #8A6500; Low #526779 with a border; Success/Completed #1F7A4A; Running #202A32 with an animated indicator; Failed #B42332 outline; Pending #526779.

Contrast: every text/background pair in both themes meets WCAG AA (4.5:1 for text, 3:1 for large text and for UI borders/icons). Do not change colors from the Stitch exports except to fix a contrast failure, and record each such change in docs/ASSUMPTIONS.md.

Typography: one modern sans-serif for the UI, one monospace for hashes, IDs, paths, commands, and PIDs. Strong page headings, compact readable technical data. 4/8 px spacing scale, minimal border radius (2-6 px), subtle borders instead of heavy shadows.

3. Application shell (all authenticated pages)
- Left sidebar, collapsible, ForensIQ logo, icons, active indicator, tooltips when collapsed, identical dimensions/typography on every page. Items in this order: Dashboard, Cases, Evidence, Investigations, Findings, Reports, Process Tree, Correlation Graph, Incident Timeline, AI Investigation, Activity History, Notifications, Settings.
- Top bar: breadcrumbs, page title, global search (opens the Search Results page), notifications bell with real unread count, avatar with account menu (profile, theme toggle, sign out).
- A sidebar item whose backend feature is not implemented yet is visibly disabled with a "Not available yet" tooltip, never a dead link or a fake page. As each backend phase lands, enable its item.
- Role-based visibility: Supervisor-only items/actions (Assign Investigator, workspace members, approve reports, workspace audit log) are hidden or disabled for Investigators. The UI is never the security boundary: the API enforces it.

4. The 16 Stitch screens and what each needs from the backend
1) Landing (public): static marketing page, links to Login/Register. No fake statistics, no pricing, no testimonials. Copy must say the platform is for manual memory-dump analysis and that findings require investigator review.
2) Login: email, password with visibility toggle, Remember Me (controls refresh-cookie lifetime), Forgot Password link, field-level validation, generic error "Invalid email or password" (no user enumeration), lockout message, rate-limit (429) handling.
3) Register: full name, email, password, confirm, live password-requirement checklist (same rules as the server, >= 12 chars etc.), validation states.
4) Forgot Password: email field; ALWAYS shows the same success message whether or not the email exists. Backend: POST /api/v1/auth/forgot-password and /auth/reset-password with one-time hashed expiring tokens and an IEmailSender interface whose default implementation writes to a dev-only log sink (no real email provider). Rate limited. Add to Phase 3 scope and docs.
5) Dashboard: welcome + current date, New Case and Upload Evidence actions, 5 stat cards (Total Cases, Active Investigations, Pending Analysis Jobs, Reviewed Findings, Generated Reports), 4 charts (Cases by Status, Findings by Severity, Analysis Jobs Status, Investigation Activity over time), Recent Cases table, Recent Activity feed. Backend: GET /api/v1/dashboard/summary (short-TTL cached, scoped by role/workspace). Every chart has a table-alternative toggle.
6) Cases List: search, filters (Status, Priority, Investigator, Date), sortable table (Case ID, Name, Description, Assigned Investigator, Priority, Status, Created, Updated, Actions), pagination, loading/empty/no-results states. Statuses shown: Open, In Progress, Under Review, Completed (= Closed), Archived.
7) Create/Edit Case: Case Name, Description, Reference Number, Priority, Assigned Investigator (Supervisor only), Tags; validation; success toast; uses Idempotency-Key; edit handles 409 (RowVersion) with a clear "changed by someone else" dialog.
8) Case Details: header (ID, name, status, priority, investigator, dates, Edit, More Actions), tabs Overview / Evidence / Analysis / Findings / Timeline / Reports / Activity; overview with description, investigation progress, evidence summary, analysis summary, critical findings, assigned team, recent activity, and the workflow stepper (Evidence Collection, Forensic Analysis, Artifact Extraction, Correlation, Findings Review, Report Generation) driven by REAL state, never a static progress bar. Tabs whose backend is not ready are disabled.
9) Assign Investigator: side panel from Case Details (Supervisor only): investigator picker with info, current assignment, confirmation, assignment history (from the audit log).
10) Evidence List: search, filters (Case, File Type, Analysis Status, Upload Date), table (Evidence ID, File Name, Case, File Type, Size, Upload Date, Hash/Integrity status, Analysis Status, Actions). UI status labels: Uploaded, Queued, Processing, Analyzed, Failed (mapped from backend states; show RawDeleted as a "Raw dump deleted" detail).
11) Evidence Upload: drag and drop + browse, supported types (.raw, .dmp, .mem, from server config), file preview + metadata, case selection, description, chunked resumable upload with real chunk progress, states Waiting / Uploading / Uploaded / Failed, resume after reconnect, SHA-256 shown after completion (server-computed). Text must state that upload is MANUAL; never imply automatic acquisition.
12) Evidence Details: metadata, original SHA-256 with copy button, integrity status, processing status, description; sections Metadata / Analysis Runs / Extracted Artifacts / Related Findings / Activity (custody log). Actions by state: Start Analysis, View Analysis Results, Retry (only downstream stages when supported; for a Volatility failure show "A new upload is required because the raw dump is deleted after processing"), Return to Case. Show the raw-dump lifecycle truthfully: after deletion show deletion time and the deletion outcome/limitations from the custody log; never imply the dump is still stored.
13) Analysis Status: job ID, evidence, case, type, start time, status, duration, 5 stages (Evidence Validation, Volatility Analysis, Artifact Extraction, Result Normalization, Analysis Completion) with real status, timestamps, and error details; per-plugin status drill-down; live via SSE with polling fallback; state survives refresh/navigation; NO fake percentage. Actions: View Results, Retry when supported, Back to Evidence, Cancel when allowed.
14) Analysis Results: summary header, artifact category tabs (Processes, Network Connections, Loaded Modules, Handles, System Information, Other), process table (Name, PID, PPID, Start Time, User/Owner, Suspicious Indicator) and network table (Local Address, Remote Address, Port, Protocol, Associated Process, Suspicious Indicator), search, sorting, filtering, expandable row details in a right-side drawer, links to related findings, virtualized rows for large data, keyset pagination. Suspicious indicators come from documented rules, with a "why" tooltip.
15) Global Search Results: query, count, category filters (Cases, Evidence, Findings, Reports, Investigators), result type, title, short description, related Case ID, last updated, direct navigation; empty/loading/no-results states. Backend: GET /api/v1/search?q=&type= (object-level authorized, paginated, max 100, indexed prefix search, never leaks cases the user cannot access).
16) Component Reference: a real route /design-system, visible only in Development builds (not in production navigation). It uses the actual shared components and shows every component in both themes with a toggle, so it documents the real design system.

5. Product honesty rules for all copy and UI
- Memory dump upload is manual. AI output is advisory: always label AI-generated content "AI interpretation" and distinguish it from Observed artifacts, Rule matches, and Investigator conclusions. Never present AI as a source of verified facts. Findings need investigator review; only Confirmed findings go into reports by default.
- Evidence and artifacts are traceable: every finding links to its evidence (drill-down Finding -> Evidence -> Artifact -> Plugin output -> Process/IOC -> Timeline event). No dead-end pages.
- Do not invent integrations. Clearly label any seed/demo data as demo data (seed data only exists in dev databases created by the CLI).
- All forensic strings (process names, command lines, file names) are untrusted: escape, truncate with expand, monospace, never dangerouslySetInnerHTML.

6. Screens NOT designed yet (Part 2 of the Stitch work): Findings review, Process Tree, Correlation Graph, Incident Timeline, MITRE heatmap, IOC list, AI Investigation chat, Reports, Activity History, Notifications page, Settings/Profile, Workspace members, Run comparison, Investigations list. Build them in Phase 8 in the SAME design system (same tokens, shell, tables, drawers, badges, both themes) and, when I provide Part 2 exports, restyle them to match. Until then follow the main specification for their behavior.

7. Frontend implementation rules (in addition to the main spec)
- React + TypeScript (strict) + Vite, Tailwind with the tokens above, shadcn/ui components restyled to the tokens (no default blue shadcn theme anywhere), Lucide icons, TanStack Query/Virtual, Zod, Recharts (colors from tokens only).
- Component library first: Button (primary/secondary/destructive/ghost), inputs, selects, date picker, table, tabs, badges (status + severity), modal/confirm dialog, toast, empty state, skeleton, progress, pagination, drawer, breadcrumb, sidebar, top bar are built BEFORE pages. The /design-system route renders them in both themes.
- Responsive: desktop-first 1440 frame, usable on tablet and mobile (sidebar collapses to a drawer, tables scroll inside their own container or switch to stacked rows).
- Accessibility: keyboard navigation, visible focus ring, ARIA labels, contrast AA in both themes, charts with table alternatives, copy buttons announce success.
- Tests: Vitest for shared components (render in both themes) and key flows; extend the Playwright flow: login -> create case -> assign -> upload -> start analysis -> view status -> view results -> search, plus a theme-toggle persistence check.
- Visual verification: after building each page, run it, capture 1440x1024 screenshots in dark AND light, compare against the matching Stitch PNGs, list differences in docs/UI_VERIFICATION.md, and fix the visible ones. Never claim "matches the design" without that comparison.

--- END UI SPEC (verbatim) ---