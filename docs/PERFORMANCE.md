# Performance

Status: Phase 5 backend. No performance claims are made until measurements are recorded here.

## Rules applied from the start
- Pagination on every list endpoint, hard max page size 100.
- `AsNoTracking()` + projection DTOs for reads.
- Keyset pagination for audit/timeline/artifact feeds; offset for small lists.
- Indexes only for implemented query patterns; documented with the query they serve.
- Bulk inserts for normalized artifacts and timeline events in Phase 6–7.
- Blobs on disk, references in SQL; never loaded by list queries.
- `IMemoryCache` for read-mostly catalogs (MITRE, scoring rules) and short-TTL dashboard counters.
- Response compression, HTTP/2, `AddDbContextPool`, `EnableRetryOnFailure`.
- Slow-query logging (>300 ms) once endpoints exist.

## Phase 5 implementation notes (not measurements)
- Upload chunks are streamed through an 81,920-byte buffer and hashed with `IncrementalHash`; a whole
  dump is never buffered in memory. The `IEvidenceStorage` port owns all file IO under the protected
  root, with server-generated names.
- Chunk writes and raw-dump deletions are serialised per API process by semaphores. The durable
  `JobRecords` lease deduplicates sweeps; the in-process worker is single-instance only.
- The evidence list, custody list and session reads use projections/`AsNoTracking()` and the hard page
  size cap of 100. Evidence downloads stream from disk with range processing enabled.
- Integration tests exercise real streaming, hashing, rollback and deletion against LocalDB, but they
  are correctness tests. They do **not** establish throughput or latency figures.

## Measurement plan
- 50k-artifact seed in Phase 9.
- Record p50/p95 and query counts for: case list, finding list, timeline page, artifact page, audit page, dashboard counters.
- Record upload/hash throughput, chunk-write latency, download streaming latency and sweep duration with
  representative dump sizes once a non-development storage volume is available.
- Record the exact commands and environment. If a measurement cannot be run, record "not verified" and why.
- Phase 5 measurement status: **not verified** (LocalDB correctness tests only; no production-like
  volume, no load run and no Docker/Testcontainers environment on this machine).
