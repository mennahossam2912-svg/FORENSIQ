# ForensIQ report export

This folder is a self-contained evidence package for the database and code design sections of the
graduation report. It contains no secrets and no real evidence data.

| File | Contents |
|---|---|
| `schema.sql` | Exact copy of `database/forensiq-schema.sql`, generated from the applied EF Core migration. Applies with `sqlcmd -I` because of filtered indexes. |
| `tables.md` | All 33 application tables grouped exactly as in the Phase 2 report; columns, types, nullability, defaults, keys, foreign keys with delete behaviour, unique/CHECK constraints and indexes. The 14 core tables are marked in bold. |
| `erd-identity.mmd` | Mermaid ERD: identity and tenancy. |
| `erd-cases-evidence.mmd` | Mermaid ERD: cases and evidence. Cross-group tables are stubs. |
| `erd-analysis.mmd` | Mermaid ERD: analysis. Cross-group tables are stubs. |
| `erd-investigation-reports.mmd` | Mermaid ERD: investigation, reporting and AI. Cross-group tables are stubs. |
| `seed-description.md` | Fake accounts, sample rows, how to run the seeder and honest limitations. |
| `differences.md` | Per-table differences between the described core tables and the implementation. |
| `code/` | Unchanged copies of all 13 entity source files (`src/ForensIQ.Core/Entities`), all 12 Fluent configuration files (`src/ForensIQ.Infrastructure/Persistence/Configurations`), `AppDbContext`, and the `InitialCreate` migration (without Designer). Copies are byte-identical to the repository sources. |

Related documents outside this package:

- `../BUILD_BRIEF.md` — binding phase scope.
- `../DATABASE.md` — database design rules and conventions.
- `../erd.md` — full ERD and foreign-key catalogue.
- `../ASSUMPTIONS.md` — recorded decisions, including the Phase 2 schema reconciliation.
- `../PHASE_2_REPORT.md` — verification evidence and table counts.

All content is synthetic demo data. The product has no billing, plans, credits, subscriptions or
pricing.
