# Stitch design exports

This folder holds the approved Google Stitch screen exports. They are the **visual source of truth**
for the frontend (see `docs/UI_DESIGN_SPEC.md`), subject to the security/data/honesty rules: real
backend data always replaces illustrative text.

## Current inventory

All **32 screens** are present as dark (plain) PNGs. All **32 light-theme versions** are present with
the `Light N.` prefix. The files were supplied in this shape and are not renamed, so the visual
verification record can map them by number.

| # | Screen | Dark file | Light file |
|---|---|---|---|
| 1 | Landing Page | `1. Landing Page.png` | `Light 1. Landing Page.png` |
| 2 | Login | `2. Login.png` | `Light 2. Login.png` |
| 3 | Registration | `3. Registration.png` | `Light 3. Registration.png` |
| 4 | Organization Onboarding | `4. Organization Onboarding.png` | `Light 4. Organization Onboarding.png` |
| 5 | Supervisor Dashboard | `5. Supervisor Dashboard.png` | `Light 5. Supervisor Dashboard.png` |
| 6 | Investigator Dashboard | `6. Investigator Dashboard.png` | `Light 6. Investigator Dashboard.png` |
| 7 | Supervisor: All Cases | `7. Supervisor_ All Cases.png` | `Light 7. Supervisor_ All Cases.png` |
| 8 | Investigator: Accessible Cases | `8. Investigator_ Accessible Cases.png` | `Light 8. Investigator_ Accessible Cases.png` |
| 9 | Case Details Overview | `9. Case Details Overview.png` | `Light 9. Case Details Overview.png` |
| 10 | Case Evidence Library | `10. Case Evidence Library.png` | `Light 10. Case Evidence Library.png` |
| 11 | Evidence Upload & Registration | `11. Evidence Upload & Registration.png` | `Light 11. Evidence Upload & Registration.png` |
| 12 | Investigation Workspace | `12. Investigation Workspace.png` | `Light 12. Investigation Workspace.png` |
| 13 | Notes & Findings | `13. Notes & Findings.png` | `Light 13. Notes & Findings.png` |
| 14 | Assign Investigators & Share Case | `14. Assign Investigators & Share Case.png` | `Light 14. Assign Investigators & Share Case.png` |
| 15 | Collaboration & Change Log | `15. Collaboration & Change Log.png` | `Light 15. Collaboration & Change Log.png` |
| 16 | Case Review & Export | `16. Case Review & Export.png` | `Light 16. Case Review & Export.png` |
| 17 | Findings List | `17. Findings List.png` | `Light 17. Findings List.png` |
| 18 | Finding Details & Review | `18. Finding Details & Review.png` | `Light 18. Finding Details & Review.png` |
| 19 | Process Tree | `19. Process Tree.png` | `Light 19. Process Tree.png` |
| 20 | Process Details Panel | `20. Process Details Panel.png` | `Light 20. Process Details Panel.png` |
| 21 | Evidence Correlation Graph | `21. Evidence Correlation Graph.png` | `Light 21. Evidence Correlation Graph.png` |
| 22 | Correlation Details | `22. Correlation Details.png` | `Light 22. Correlation Details.png` |
| 23 | Incident Timeline | `23. Incident Timeline.png` | `Light 23. Incident Timeline.png` |
| 24 | Timeline Event Details | `24. Timeline Event Details.png` | `Light 24. Timeline Event Details.png` |
| 25 | AI Investigation Workspace | `25. AI Investigation Workspace.png` | `Light 25. AI Investigation Workspace.png` |
| 26 | AI Response Details | `26. AI Response Details.png` | `Light 26. AI Response Details.png` |
| 27 | Reports List | `27. Reports List.png` | `Light 27. Reports List.png` |
| 28 | Report Generation | `28. Report Generation.png` | `Light 28. Report Generation.png` |
| 29 | Report Preview & Details | `29. Report Preview & Details.png` | `Light 29. Report Preview & Details.png` |
| 30 | Activity History | `30. Activity History.png` | `Light 30. Activity History.png` |
| 31 | Notifications Center | `31. Notifications Center.png` | `Light 31. Notifications Center.png` |
| 32 | User Profile & Settings | `32. User Profile & Settings.png` | `Light 32. User Profile & Settings.png` |

## Coverage gaps for the first frontend slice

The requested slice names nine screens. The exports cover seven of them directly and split two into
role variants (Supervisor/Investigator Dashboard and Supervisor/Investigator Cases). There is **no
export** for:

- **Forgot Password** — build from `docs/UI_DESIGN_SPEC.md` section 4.4 and the auth form styling
  taken from screens 2/3.
- **Create Case** — build from `docs/UI_DESIGN_SPEC.md` section 4.7 and the form/table styling taken
  from screens 7/9.

The missing screens are built from the written spec, not invented as mock pages, and the gap is
recorded in `docs/ASSUMPTIONS.md`.

## Rules for the exports

- Exports are 1440×1024. The implementation is compared at that frame and must remain responsive below it.
- Dark is the default theme. Light versions use the same layout and only change colour tokens.
- Stitch HTML, where present, is a spacing/structure reference only. Its illustrative data must never
  be shipped.
- If a conflict exists between a screen and a security, data or honesty rule, the rule wins and the
  deviation is recorded in `docs/ASSUMPTIONS.md`.
- Screens without an export (or without a light variant) are built from the written spec and the
  semantic tokens; the gap is recorded rather than hidden.
- The visual comparison is recorded in `docs/UI_VERIFICATION.md`. Screenshots are evidence; a claim
  of "matches the design" is only made after a human or vision-capable reviewer compares them.
