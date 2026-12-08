# API contract

## Hosting and contracts

- Configure Kestrel and `Properties/launchSettings.json` consistently for `http://localhost:5000` and `https://localhost:7000` in local development. The HTTPS listener uses a trusted local development certificate.
- Allow CORS requests from exactly `http://localhost:4200`, including the GET/POST methods and headers needed for JSON requests. Do not enable credentials for the MVP.
- Use JSON and record DTOs. Creation accepts `name` and `websiteUrl`; a company response contains `id`, `name`, `websiteUrl`, and derived `domain`.
- Directory items add `relevanceScore`, a number from 0 to 100 calculated as specified in `03-validation-relevance.md`.
- Return errors as RFC 7807 `ProblemDetails` with `application/problem+json`. Validation errors use `ValidationProblemDetails` with an `errors` dictionary keyed by `name`, `websiteUrl`, or the relevant query parameter. Include `type`, `title`, `status`, and `instance`; do not expose stack traces.

## Endpoints

| Request | Success | Failure |
| --- | --- | --- |
| `POST /api/companies` | `201 Created`, company response body, and `Location: /api/companies/{id}` identifying the created resource | `400 Bad Request` for malformed input, field validation, or failed website relevance |
| `GET /api/companies/{id:guid}` | `200 OK` with company response | `404 Not Found` ProblemDetails for an unknown ID |
| `GET /api/companies?search=&name=&domain=&sortBy=relevance` | `200 OK` with an array of directory items | `400 Bad Request` ProblemDetails for unsupported `sortBy` values |

The GUID route constraint rejects non-GUID paths as unmatched routes (`404`). Missing or invalid POST bodies produce `400` validation responses. A relevance failure is attached to `websiteUrl` with a useful message.

## Unified directory query

- All query parameters are optional. Trim values; absent, empty, or whitespace-only filters are ignored.
- `search` performs case-insensitive matching against the name and domain, including the similarity rules in `03-validation-relevance.md`.
- `name` filters by case-insensitive substring of the stored company name. `domain` filters by case-insensitive substring of the normalized domain. Normalize domain filters to lowercase and remove a leading `www.`.
- Combine supplied filters with AND. For `search`, a match against either name or domain qualifies.
- `sortBy` defaults to `relevance`; the MVP supports only `relevance`. Sort by score descending, then name case-insensitively ascending, then ID ascending for deterministic ties.
- With no `search`, return score `0` for every matching company and use the same tie breakers. Filtering alone does not change relevance scores.
- Return `[]` with `200 OK` when the repository is empty or no companies match. The MVP returns the complete matching array without pagination.
