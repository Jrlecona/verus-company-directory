# Testing and definition of done

## xUnit unit tests

Use `Verus.Companies.Tests` targeting `net10.0`. Cover:

- Relevance heuristics: corporate stop-words, casing, punctuation, `www`, hyphenated domains, multi-label public suffixes, exact and substring matches, Levenshtein scores below/at/above `0.75`, unrelated names, and empty normalized candidates.
- Validation boundaries: null/empty/whitespace names, trimming, lengths 1/2/150/151, valid HTTP/HTTPS URLs, IDNA hosts, malformed and relative URLs, unsupported schemes, invalid labels/TLDs, IP addresses, and localhost.
- Application logic: successful creation, rejection without persistence, ID lookup, combined filters, ranking formula and rounding, deterministic ties, empty queries/results, cancellation propagation, and repository errors.
- Repository/seeding behavior: concurrent inserts, stable snapshots, shared request-visible data, seeding disabled by default, explicit opt-in, and idempotent seed execution.

Use deterministic fixtures and fakes; MVP tests must not depend on live websites or DNS responses.

## API integration tests

Use `WebApplicationFactory` with an isolated repository per test host:

- Valid POST returns `201`, the expected record contract, and a `Location` that can be retrieved with GET.
- Invalid bodies, field violations, and relevance failures return `400` RFC 7807 validation responses with usable field keys; no company is inserted.
- Existing and unknown GUIDs return `200` and `404` respectively; non-GUID routes return `404`.
- Unified directory queries return correctly filtered and ranked arrays, deterministic ties, and `200` with `[]` for empty/no-match results. Unsupported sorting returns `400`.
- CORS permits the configured Angular origin and supplies no allow-origin header for unapproved origins; verify JSON POST preflight behavior.
- Default configuration starts empty; explicit `SeedSampleData=true` enables valid sample data.

`WebApplicationFactory` does not prove actual Kestrel port binding. Verify the documented HTTP/HTTPS listeners separately during local startup.

## README requirements

The implementation README must describe prerequisites (.NET 10 SDK, the selected Angular-compatible Node.js version and package manager), repository layout, dependency restore, backend/frontend startup commands, test commands, and local HTTPS certificate setup. Document both API URLs, the Angular URL/CORS origin, environment configuration, and `SeedSampleData=false` by default with an opt-in example.

Include sample create/get/search requests, validation and ProblemDetails examples, the ranking formula, Clean Architecture dependency rules, in-memory data loss on restart, heuristic relevance limitations, and the future DI extension for live metadata validation.

## Completion criteria

- All five backend projects and the standalone Angular app follow the approved specifications and repository rules.
- Backend builds and xUnit unit/integration tests pass; Angular strict compilation and production build pass.
- Verify the submission success/error flow, displayed backend field errors, directory search/filter ordering and scores, stale-search cancellation, and accessible empty/loading/error states.
- Verify local listeners at ports 5000/7000, frontend access from port 4200, optional seeding, and README commands from a clean checkout.
- External contracts use record DTOs; controllers contain no business logic; boundaries use async/cancellation; logs use structured `ILogger` messages.
- No unapproved live metadata fetching or durable database is added to the MVP.

The current SDD milestone is complete when `AGENTS.md` and these five specifications are populated and mutually consistent. Implementation and its checks are a later, explicitly requested phase; do not create C# or Angular code during this milestone.
