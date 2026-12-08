# Verus Company Directory

A .NET 10 REST API and standalone Angular application for submitting companies and finding them by name or website domain. The implementation follows the contracts in [`specs/`](specs/).

## Architecture and design decisions

| Project | Responsibility | Direct project references |
| --- | --- | --- |
| `backend/Verus.Companies.Domain` | Immutable company entity, name/URL invariants, offline public-suffix rules | None |
| `backend/Verus.Companies.Application` | Record DTOs, use cases, validation strategies, search ranking, repository/seeder interfaces | Domain |
| `backend/Verus.Companies.Infrastructure` | Thread-safe in-memory repository and optional sample seeder | Application, Domain |
| `backend/Verus.Companies.Api` | HTTP binding, response mapping, dependency injection, ProblemDetails, CORS | Application, Infrastructure |
| `backend/Verus.Companies.Tests` | xUnit unit tests and `WebApplicationFactory<Program>` integration tests | Projects under test |
| `frontend` | Angular standalone components, typed HTTP service, reactive forms, directory UI, acceptance tests | HTTP API |

Clean Architecture keeps dependencies pointing inward. Controllers delegate to `ICompanyService`; validation and ranking live outside the HTTP layer. External requests and responses use immutable C# record DTOs, and domain entities are never returned by controllers. Async boundaries propagate cancellation tokens. Structured `ILogger` messages record creation, queries, and validation failures without logging submission contents.

`IRelevanceValidator` uses the Strategy Pattern. The MVP registers `DomainHeuristicRelevanceValidator`, which normalizes company names, removes corporate stop-words, extracts registrable-domain tokens, and compares exact, substring, and Levenshtein similarity. Creation requires a score of at least `0.75`. Subdomains do not establish relevance. The embedded [Public Suffix List](https://publicsuffix.org/list/) supports multi-label suffixes and IDNA hosts without live DNS or HTTP requests. Its version and license are retained in `backend/Verus.Companies.Domain/Data/public_suffix_list.dat`; refresh that snapshot as suffix rules change.

A future `LiveHttpMetadataRelevanceValidator` can implement the same interface and replace the DI registration in the API composition root. That implementation would need timeouts, bounded redirects, cancellation, SSRF protections, and an explicit failure policy. Live metadata fetching is outside the MVP.

`InMemoryCompanyRepository` is a singleton backed by `ConcurrentDictionary<Guid, Company>`. Atomic insertion prevents overwriting an existing ID. Reads return defensive entity copies and read-only collection snapshots. Data is shared across requests within one process and **lost when the backend restarts**. There is no durable database or cross-process synchronization.

## Prerequisites

- **.NET 10 SDK**, with all backend projects targeting `net10.0`.
- **Node.js 24.15.0 or later within Node 24**, or another version supported by `frontend/package.json`: `^22.22.3 || ^24.15.0 || >=26.0.0`.
- **npm**; the project records npm `11.19.1` and includes `package-lock.json`.
- Angular CLI is installed locally with the frontend dependencies. A global installation is unnecessary; npm scripts use the local CLI. The app uses Angular `22.3`.
- `curl` for the API examples below.

Check your installed versions with `dotnet --version`, `node --version`, and `npm --version`.

## Run the backend

Run these commands from the repository root:

```sh
dotnet restore backend/Verus.Companies.sln
dotnet dev-certs https --trust
dotnet run --project backend/Verus.Companies.Api
```

Trusting the development certificate may prompt for operating-system approval. Both local listeners are configured in `appsettings.json` and `Properties/launchSettings.json`:

| Service | URL |
| --- | --- |
| Backend HTTP | `http://localhost:5000` |
| Backend HTTPS | `https://localhost:7000` |
| Companies endpoint | `http://localhost:5000/api/companies` |
| Angular development server | `http://localhost:4200` |

Both backend listeners serve the API. The HTTPS listener requires a usable development certificate. If HTTPS clients report an untrusted certificate, complete the certificate-trust step for your operating system. Keep the backend running while using the frontend or curl examples.

### Configuration and sample data

`backend/Verus.Companies.Api/appsettings.json` contains `SeedSampleData: false`. The default startup leaves the directory empty. To opt in for one run:

```sh
dotnet run --project backend/Verus.Companies.Api -- --SeedSampleData=true
```

The seeder validates sample companies and uses deterministic IDs with idempotent insertion. The samples are `Acme Inc` and `Blue Sky LLC`; enabling seeding does not add duplicates when the seeder runs again in the same host.

.NET configuration supports appsettings files, environment variables, and command-line overrides. The Angular API base URL is centralized in [`frontend/src/environments/environment.ts`](frontend/src/environments/environment.ts), defaulting to `http://localhost:5000/api`. CORS permits exactly `http://localhost:4200` for GET/POST and JSON headers, without credentials. If you change the frontend origin, update the API CORS policy accordingly.

## Run the frontend

In a second terminal, from the repository root:

```sh
cd frontend
npm install && npm start
```

Open **http://localhost:4200**. For reproducible dependency installation from the lockfile, use `npm ci` instead of `npm install`.

The reactive submission form trims values, shows client validation and exact backend field/relevance messages, prevents duplicate submissions while pending, and confirms a `201 Created` response. Successful creation refreshes the directory. Search, name, and domain filters combine on the server. Filter changes debounce for 300 ms and cancel stale requests. Search results display relevance scores; loading, retryable errors, an empty directory, and no-match results have distinct states.

## Build and test

From the repository root:

```sh
dotnet build backend/Verus.Companies.sln --warnaserror
dotnet test backend/Verus.Companies.sln --warnaserror
```

From `frontend`:

```sh
npm test
npm run build
```

The backend suite uses xUnit and isolated `WebApplicationFactory<Program>` hosts. Tests cover domain boundaries, relevance heuristics, ranking, cancellation, repository failures and concurrency, seeding, HTTP contracts, ProblemDetails, and CORS. Frontend acceptance tests use Angular TestBed, Vitest, jsdom, and mocked HTTP responses; they cover form feedback, directory refresh, filters, scoring display, stale-request cancellation, and loading/error/empty states. Tests do not contact company websites or require live DNS.

Production frontend output is written to `frontend/dist/verus-company-directory/browser`.

## API examples

These examples use the HTTP listener and can run from any directory while the backend is running. Replace the base URL with `https://localhost:7000` to use HTTPS after trusting the development certificate.

### Create a company

```sh
curl -i -X POST http://localhost:5000/api/companies \
  -H 'Content-Type: application/json' \
  -d '{"name":"Acme Inc","websiteUrl":"https://www.acme.com"}'
```

Expect `201 Created`, a `Location` header ending in `/api/companies/{id}`, and a JSON body shaped as follows (the ID is generated by the server):

```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "name": "Acme Inc",
  "websiteUrl": "https://www.acme.com/",
  "domain": "acme.com"
}
```

### Get a company by ID

Copy the returned ID into `COMPANY_ID`:

```sh
COMPANY_ID='paste-the-created-company-guid-here'
curl -i "http://localhost:5000/api/companies/$COMPANY_ID"
```

Expect `200 OK` for an existing company. An unknown GUID returns `404 Not Found` with ProblemDetails:

```sh
curl -i http://localhost:5000/api/companies/99999999-9999-4999-8999-999999999999
```

### List, search, and filter companies

```sh
# List all companies; an empty repository returns 200 with [].
curl -i http://localhost:5000/api/companies

# Rank by relevance to a search term.
curl -i --get http://localhost:5000/api/companies \
  --data-urlencode 'search=acme' \
  --data-urlencode 'sortBy=relevance'

# Combine search, name, and domain filters (AND semantics).
curl -i --get http://localhost:5000/api/companies \
  --data-urlencode 'search=acme' \
  --data-urlencode 'name=Inc' \
  --data-urlencode 'domain=acme.com' \
  --data-urlencode 'sortBy=relevance'

# No matching companies also returns 200 with [].
curl -i --get http://localhost:5000/api/companies \
  --data-urlencode 'name=no such company'
```

All query parameters are optional. Empty values are ignored, name/domain filters use case-insensitive substring matching, and `relevance` is the only supported sort mode. Directory items include `relevanceScore` on a 0–100 scale. With no meaningful search, scores are zero and results sort by name then ID. Search results sort by score descending, then name case-insensitively ascending, then ID ascending. The MVP returns the complete matching array without pagination.

### Validation and ProblemDetails

Names are required and must contain 2–150 characters after trimming. Website URLs must be absolute HTTP/HTTPS URLs with a valid DNS host and TLD; IP literals and localhost are rejected. A valid URL must also pass relevance validation before anything is persisted.

```sh
# Field validation failure: 400 Bad Request.
curl -i -X POST http://localhost:5000/api/companies \
  -H 'Content-Type: application/json' \
  -d '{"name":"A","websiteUrl":"not-a-url"}'

# Structurally valid URL, unrelated domain: 400 Bad Request.
curl -i -X POST http://localhost:5000/api/companies \
  -H 'Content-Type: application/json' \
  -d '{"name":"Acme","websiteUrl":"https://zzzz.com"}'

# Unsupported sorting: 400 Bad Request.
curl -i 'http://localhost:5000/api/companies?sortBy=name'
```

Errors use RFC 7807 `application/problem+json`. A relevance rejection has this shape:

```json
{
  "type": "about:blank",
  "title": "Validation failed.",
  "status": 400,
  "detail": "Correct the invalid request and try again.",
  "instance": "/api/companies",
  "errors": {
    "websiteUrl": ["Website domain must be relevant to the company name."]
  }
}
```

### Search scoring

For a nonempty normalized query:

```text
relevanceScore = round(100 × (0.60 × N + 0.30 × D + 0.10 × E), 2)
```

`N` is the best query/name similarity, `D` is the best query/registrable-domain similarity, and `E` is 1 for an exact normalized full-name or domain-label match, otherwise 0. Candidate comparisons include meaningful tokens and concatenated forms. Exact similarity is 1; substring similarity is shorter length divided by longer length; otherwise similarity is `1 − Levenshtein distance / maximum length`. Midpoints round away from zero. A search includes a company when `max(N, D) >= 0.75`, before applying any explicit name/domain filters.

Relevance measures textual similarity. It does not establish website ownership, legitimacy, availability, or HTTP metadata accuracy.

## Definition-of-done audit

Audit date: **December 8, 2026**. Requirements are defined in [`specs/05-testing-dod.md`](specs/05-testing-dod.md).

| Requirement group | Evidence and status |
| --- | --- |
| Five `net10.0` projects, inward dependencies, thin controllers, external record DTOs | Source/project-reference review passed; API responses map through `ICompanyService` to DTOs. |
| Name/URL edge cases and exact, suffix, subdomain, substring, fuzzy, unrelated, empty relevance candidates | Covered by passing xUnit tests. |
| Creation, rejected persistence, ID lookup, combined filters, formula/rounding, tie ordering, empty results, cancellation, repository failures | Covered by passing xUnit tests. |
| Concurrent repository access, defensive snapshots, shared request data, default-disabled/opt-in/idempotent seeding | Covered by passing repository and integration tests. |
| POST 201/400, retrievable Location, GET 200/404, invalid GUID route, ranked/filtered/empty searches, unsupported sort | Covered by passing isolated `WebApplicationFactory` integration tests. |
| CORS origin restrictions and JSON POST preflight | Covered by passing integration tests, including CORS on validation errors. |
| Frontend submission success/errors, exact field feedback, refresh, filtering/order/scores, cancelled stale searches, loading/error/empty states | Covered by 12 passing Angular component/service acceptance tests using jsdom. |
| Accessible labels, associated field errors, live status/alert regions, narrow-screen styles | Source/DOM checks passed. Real-browser visual, keyboard, and assistive-technology verification remains pending because browser access is unavailable in the audit environment. |
| Backend build/tests and strict Angular production build | Backend build passed with zero warnings/errors; all 87 backend tests and 12 frontend tests passed. Strict Angular production build passed. |
| Ports 5000/7000, frontend port 4200, source-only restore/startup instructions | Verified from a source-only temporary copy without existing build artifacts or dependencies: restore, build, tests, `npm ci`, frontend production build/tests, both startup commands, and the sample-data opt-in command. Live HTTP/HTTPS API requests, DTO shape, create/get/search/filter/error responses, CORS preflight, and frontend HTTP 200 passed. |
| Async/cancellation, structured logging, no live metadata fetching or durable database | Source review passed; relevant cancellation and failure paths are tested. |
| README prerequisites, restore/run/test commands, HTTPS, URLs/CORS/configuration/seeding, examples, architecture, formula, limitations, future strategy | Documented above. |

The HTTPS smoke check accepted the local development certificate without validating trust; the certificate was untrusted on the audit machine. Complete `dotnet dev-certs https --trust` for normal trusted HTTPS development.

Full acceptance remains conditional on the real-browser accessibility and layout checks; jsdom tests do not validate rendering, actual browser networking, or screen-reader behavior.
