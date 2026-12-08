# Architecture

## Repository layout

Create exactly five backend projects under `/backend`, all targeting `net10.0`:

| Project | Responsibility | Project dependencies |
| --- | --- | --- |
| `Verus.Companies.Domain` | Company entity and domain invariants | None |
| `Verus.Companies.Application` | Use cases, validation strategies, scoring, DTO records, persistence and seeding abstractions | Domain |
| `Verus.Companies.Infrastructure` | In-memory persistence and sample-data seeding | Application, Domain |
| `Verus.Companies.Api` | Controllers, HTTP contracts, configuration, DI composition root | Application, Infrastructure |
| `Verus.Companies.Tests` | xUnit unit and API integration tests | Projects under test |

The Angular application lives under `/frontend`. Controllers contain no business logic. Infrastructure implementations are selected in Api dependency injection; Application never depends on Infrastructure or Api.

## Company and persistence

- A `Company` has a server-generated `Guid` ID, trimmed name, and normalized absolute website URL. Derive its normalized domain from the URL rather than accepting a separate domain on creation.
- Define `ICompanyRepository` in Application with asynchronous add, get-by-ID, and list operations accepting cancellation tokens. Listing returns a stable snapshot for application-level filtering and scoring.
- Implement `InMemoryCompanyRepository` in Infrastructure using `ConcurrentDictionary<Guid, Company>`. Register it as a singleton so requests share data. Use atomic insertion and avoid exposing mutable stored instances.
- Data is process-local and disappears on restart; there is no database or durability guarantee in the MVP.
- Application services orchestrate validation, relevance checks, repository access, and directory ranking. Failed validation must never persist a company.

## Optional sample data

- Define `ICompanySeeder` in Application with an asynchronous seed operation and implement it in Infrastructure.
- Use the configuration key `SeedSampleData`, defaulting to `false`; an absent key must leave the repository empty.
- Invoke the registered seeder at startup only when the flag is `true`. Use deterministic sample IDs and idempotent insertion to prevent duplicate seed entries.
- Keep seeding outside controllers and apply the same domain and relevance rules to sample companies.

## Cross-cutting requirements

Use record DTOs at external boundaries, asynchronous APIs with cancellation propagation, and structured `ILogger<T>` logging. Keep HTTP concerns in Api and use the validation and ranking rules in `03-validation-relevance.md`.
