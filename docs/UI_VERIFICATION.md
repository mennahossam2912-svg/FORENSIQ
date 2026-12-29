# UI Verification

## Status

Phase 4 frontend slice and the Phase 5 Evidence frontend slice are **partially verified**. This is not a
pixel-perfect sign-off. The Evidence slice was exercised against the real API with an actual chunked
upload; the captured comparisons and metrics are below.

## Evidence captured (local, 2026-12-15)

- Screenshot capture: Playwright (headless Chromium shell) at **1440x1024**, dark and light, saved under `docs/ui-screenshots/`.
- Side-by-side comparisons (Stitch design left, local implementation right) saved under `docs/ui-screenshots/comparisons/` for every screen that has a Stitch PNG in `design/stitch/`.
- API + web were run locally against seeded LocalDB `ForensIQ_Phase4Gate` (supervisor demo account, email only in report).

## Captured screenshots

| Screen | Dark | Light | Stitch compare |
|---|---|---|---|
| Landing | `docs/ui-screenshots/01-landing.png` | `docs/ui-screenshots/01-landing-light.png` | `docs/ui-screenshots/comparisons/01-landing-compare.png`, `01-landing-light-compare.png` |
| Login | `docs/ui-screenshots/02-login.png` | `docs/ui-screenshots/02-login-light.png` | `docs/ui-screenshots/comparisons/02-login-compare.png`, `02-login-light-compare.png` |
| Register | `docs/ui-screenshots/03-register.png` | `docs/ui-screenshots/03-register-light.png` | `docs/ui-screenshots/comparisons/03-register-compare.png`, `03-register-light-compare.png` |
| Forgot Password | `docs/ui-screenshots/04-forgot-password.png` | `docs/ui-screenshots/04-forgot-password-light.png` | `docs/ui-screenshots/comparisons/04-forgot-password-compare.png`, `04-forgot-password-light-compare.png` |
| Reset Password | `docs/ui-screenshots/04b-reset-password.png` | `docs/ui-screenshots/04b-reset-password-light.png` | `docs/ui-screenshots/comparisons/04b-reset-password-compare.png`, `04b-reset-password-light-compare.png` |
| Dashboard | `docs/ui-screenshots/05-dashboard.png` | `docs/ui-screenshots/05-dashboard-light.png` | `docs/ui-screenshots/comparisons/05-dashboard-compare.png`, `05-dashboard-light-compare.png` |
| Cases | `docs/ui-screenshots/06-cases.png` | `docs/ui-screenshots/06-cases-light.png` | `docs/ui-screenshots/comparisons/06-cases-compare.png`, `06-cases-light-compare.png` |
| Create Case | `docs/ui-screenshots/07-create-case.png` | `docs/ui-screenshots/07-create-case-light.png` | `docs/ui-screenshots/comparisons/07-create-case-compare.png`, `07-create-case-light-compare.png` |
| Case Details | `docs/ui-screenshots/08-case-details.png` | `docs/ui-screenshots/08-case-details-light.png` | `docs/ui-screenshots/comparisons/08-case-details-compare.png`, `08-case-details-light-compare.png` |
| Assign Investigator | `docs/ui-screenshots/09-assign-investigator.png` | `docs/ui-screenshots/09-assign-investigator-light.png` | `docs/ui-screenshots/comparisons/09-assign-investigator-compare.png`, `09-assign-investigator-light-compare.png` |

## Visible differences (honest)

These are the main visible differences observed from the side-by-side images. This is not exhaustive pixel review.

- **Landing (dark/light):** Stitch has a fuller marketing hero composition and denser product-preview treatment; implementation keeps the same structure/content intent but spacing, hero proportions, and preview-card details differ. Theme tokens follow app dark/light palette.
- **Login (dark/light):** Layout and form structure match closely (centered card, email/password/remember/forgot/create-account). Differences: exact spacing, icon treatment, border/radius/shadow feel, and copy/details differ slightly from Stitch export.
- **Register (dark/light):** Same core layout. Implementation includes required real password-helper controls (suggest/copy/strength/checklist/note) which add UI not present in the Stitch register PNG; this is an intentional functional addition required by the brief.
- **Forgot Password (dark/light):** Restyled to the new Stitch (centered icon + ?Forgot Password?? + email + send reset link + back to login). Differences remain in exact vertical rhythm, icon/background treatment, and footer microcopy.
- **Reset Password (dark/light):** Restyled to token/new-password flow; includes required password-helper controls (suggest/copy/strength/checklist/note) which are not in the Stitch PNG. Functional/security behavior preserved.
- **Dashboard (dark/light):** Real seeded data is shown (not mock cards). Differences vs Stitch: card metrics/labels reflect real available backend summary, chart/card composition and exact spacing differ, and unavailable areas are represented honestly.
- **Cases (dark/light):** Real cases table/search/filter UI is present. Differences: Stitch shows specific static rows/columns/visual density; implementation shows real seeded records and includes working filters/search/pagination controls with slightly different spacing and controls.
- **Create Case (dark/light):** Restyled into Stitch-like sectioned form (Case information + Description + action row). Differences: field set reflects real backend contract (workspace/title/reference/priority/description); no fake assignee/upload fields were added.
- **Case Details (dark/light):** Real case detail data/actions shown. Differences: Stitch layout is denser and includes design-only sections; implementation shows only real Phase 4-backed details/status/assignment/history summary.
- **Assign Investigator (dark/light):** Real assignment form shown. Differences: layout/spacing and panel treatment differ; implementation uses real workspace members and real assignment API.

## Functional verification evidence

- **Automated (passed):** Vitest + Testing Library tests passed (15 tests): password generator/checklist/length/1000-unique, route guards, theme toggle per-user persistence, login validation/auth error rendering, register password-helper fill behavior, create-case validation, cases empty/error states.
- **Automated (passed, this run):** Playwright E2E `web/e2e/supervisor-flow.spec.ts` passed (1 passed, 8.0s) on 2026-12-15 against local API + Vite (`http://127.0.0.1:5173` / `http://localhost:5000`, seeded LocalDB `ForensIQ_Phase4Gate`). Flow covered: login, dashboard seeded-data visibility, cases list/search/filter/clear, create case, case details, assign investigator (confirm dialog). The real create-case bug was fixed in app code (`CreateCasePage` passed `pageSize` as an object causing `/api/v1/workspaces?pageSize=[object Object]` 400); the page now requests `workspacesApi.list(100)` and auto-selects the first workspace when loaded. The E2E waits on real UI states (URL/visible headings/options/table rows/dialog/toast), no fixed sleeps.
- **API smoke (passed):** Direct authenticated API calls against local running API confirmed supervisor login works and `GET /api/v1/workspaces` / `GET /api/v1/cases` return seeded data.
- **UI screenshots (captured):** Dashboard/cases/case details/assign screenshots show real seeded data rendered.

## Theme toggle / password-helper real-browser check (Playwright, 2026-12-15)

Real-browser Playwright run (headless Chrome, 1440x1024) against running local app:

- **Theme toggle (public screens, verified):** Landing, Login, Register, Forgot Password, Reset Password ? clicked "Switch to dark/light theme" button, observed `document.documentElement.dataset.theme` change, reloaded page, observed theme persisted after reload. Result: all 5 toggled and persisted (dark<->light as expected per screen starting state).
- **Theme toggle (protected screens, NOT fully verified):** Dashboard/Cases/Create Case/Case Details/Assign Investigator could not be completed in the same scripted run because the seeded supervisor login was rate-limited (HTTP 429 "Too many sign-in attempts") after repeated local restarts/diagnostic logins during this session. The same `ThemeToggle` component is used by the app shell; unit test covers per-user persistence. **Manual click/reload verification on protected screens is still not confirmed.**
- **Password helper (Register, verified):** "Suggest strong password" visible/clicked; password length 20; confirm matched; password field type `text` after suggest; Copy button visible/clicked; "Copied" state visible; note "Save it in your password manager. It is not stored anywhere else." visible.
- **Password helper (Reset Password, verified):** same checks passed (suggest visible/clicked, length 20, confirm matched, type `text`, Copy/Copied visible, note visible).

## Not verified / limitations

- No pixel-perfect parity claim. Stitch comparisons still show visible differences (layout/spacing/sizes/colors/typography) across screens; only a small Create Case copy/spacing adjustment was made in this run and screenshots/comparisons were **not** re-captured after that change.
- Theme toggle manual click/reload was verified on the 5 public screens only; protected screens were blocked by rate limiting (429) during scripted verification after repeated logins. Not manually confirmed on Dashboard/Cases/Create Case/Case Details/Assign Investigator.
- No manual human review performed.
- Dev servers were started/stopped multiple times during diagnosis; final state stopped.
- No Docker/Testcontainers; SQL Server checks used LocalDB.
- Workspace contains unrelated user changes/files; this report only covers the inspected frontend slice work.

## Evidence screens (2026-12-17)

The three requested screens were captured at **1440×1024** in both themes against the running API
and Vite dev server. The API used a freshly seeded LocalDB database (`ForensIQ_EvidenceStep2`), and
the Playwright flow performed a real uploaded `.mem` file through the chunk API before the captures.
Dark is the app default; light was forced through the existing `forensiq.theme` setting.

| Screen | Dark | Light | Stitch comparison |
|---|---|---|---|
| 10 — Evidence list | `docs/ui-screenshots/10-evidence-list.png` | `docs/ui-screenshots/10-evidence-list-light.png` | `docs/ui-screenshots/comparisons/10-evidence-list-compare.png`, `10-evidence-list-diff.png`, `10-evidence-list-metrics.json` |
| 11 — Evidence upload | `docs/ui-screenshots/11-evidence-upload.png` | `docs/ui-screenshots/11-evidence-upload-light.png` | `docs/ui-screenshots/comparisons/11-evidence-upload-compare.png`, `11-evidence-upload-diff.png`, `11-evidence-upload-metrics.json` |
| 12 — Evidence details | `docs/ui-screenshots/12-evidence-details.png` | `docs/ui-screenshots/12-evidence-details-light.png` | `docs/ui-screenshots/comparisons/12-evidence-details-compare.png`, `12-evidence-details-diff.png`, `12-evidence-details-metrics.json` |

Comparison command (run from the workspace root for each pair):

```text
python web/scripts/compare_screens.py <reference> <actual> <diff.png> <metrics.json> --pair <compare.png>
```

The comparison helper used Python 3.9.13 and Pillow 11.3.0, a per-channel threshold of 12, and
4× brightness amplification for the diff PNG. The side-by-side PNG places the Stitch reference on
the left and the implementation on the right. Both source images are 1440×1024, so no resizing was
applied.

| Pair | Changed pixels | Changed ratio | MAE | RMSE |
|---|---:|---:|---:|---:|
| Screen 10 dark | 183,826 | 0.124665 | 12.0399 | 33.1658 |
| Screen 10 light | 739,293 | 0.501365 | 18.5656 | 39.4888 |
| Screen 11 dark | 139,880 | 0.094862 | 10.2544 | 31.1261 |
| Screen 11 light | 621,158 | 0.421250 | 16.3107 | 38.2414 |
| Screen 12 dark vs Investigation Workspace | 144,188 | 0.097784 | 11.9782 | 33.6955 |
| Screen 12 light vs Investigation Workspace | 1,006,002 | 0.682239 | 45.8426 | 84.1962 |

### Honest visual notes

- **Screen 10:** the implementation uses the Stitch dark/light table language and the requested
  columns, but shows real case-scoped rows and real server-side filter controls. Exact spacing,
  icon treatment and row density still differ from the static export. The light capture has a much
  larger changed ratio than the dark capture.
- **Screen 11:** the upload card, drop zone, fields and status stepper follow the requested structure.
  Additional honest controls are present for server-accepted byte/chunk progress, resumable session
  discovery, supported formats and raw-dump retention limits. These intentionally add UI not present
  in the static export.
- **Screen 12:** the exported dark/light PNG named `12` is an **Investigation Workspace**, not an
  Evidence Details screen. The implementation was built from `docs/UI_DESIGN_SPEC.md` §4.12, so the
  comparison is against a different page layout and must **not** be described as pixel parity. The
  large light-mode RMSE reflects that mismatch as well as token/spacing differences.
- No manual human pixel review was performed; the metrics quantify raw pixel differences, not
  visual equivalence or accessibility.
- The Evidence screens were captured from a real repository, not from mocks. New evidence content
  created by the E2E flow is real development data in the disposable LocalDB database.

### Functional evidence for this slice

- `npm.cmd run test:e2e`: **1 passed** in 10.1 s. `web/e2e/supervisor-flow.spec.ts` now logs in,
  creates and assigns a case, navigates to Evidence, uploads a small generated `.mem` file through
  the real multipart chunk API, waits for a 64-character server SHA-256, returns to the evidence list
  with the selected case, and finds the uploaded filename.
- `npm.cmd test`: **12 files, 31 tests passed**. New tests cover evidence labels/deletion honesty,
  upload policy and chunk math, list rendering and error state, details deletion/download rules, and
  the real-chunk upload page with a server hash.
- `npm.cmd run build` and `npm.cmd run lint`: exit 0; the Vite >500 kB chunk advisory remains.
- API and Vite servers were stopped after capture and verification.
