# Angular frontend

## Structure and API access

- Place the application under `/frontend`, using standalone components, strict TypeScript, and strictly typed reactive forms.
- Organize company submission and directory views as focused feature components, with shared typed contracts and a `CompanyApiService` responsible for HTTP access.
- Define typed creation, company, directory-item, and ProblemDetails interfaces matching `02-api-contract.md`. Use typed `HttpClient` observables and avoid `any`.
- Configure the API base URL centrally by environment. Local development uses `http://localhost:5000` or the configured HTTPS endpoint at `https://localhost:7000`; Angular runs at `http://localhost:4200`.
- The service exposes create, get-by-ID, and unified directory-query operations. Build query strings with encoded HTTP parameters, omitting empty filters.

## Submission form

- Provide labeled `Company Name` and `Website URL` inputs with reactive controls and useful required/length/URL feedback. Backend validation remains authoritative.
- Trim submitted values. Disable repeat submissions while a request is pending and show a visible progress state.
- Map backend `400` validation errors to their controls; display relevance errors under Website URL. Provide a form-level message for unrecognized error keys or general ProblemDetails errors.
- On `201`, show an explicit success state using the returned company and refresh the directory. Clear stale validation messages when resubmitting.
- Preserve entered values on failure. Show recoverable messages for network/server failures and allow retry.

## Company directory

- Provide a search field plus name and domain filters; request `sortBy=relevance` through the unified endpoint.
- Debounce text changes, avoid duplicate requests, and cancel stale searches so older responses cannot replace newer results.
- Display each company's name, website link, domain, and labeled relevance score out of 100. Preserve the backend ordering and scoring.
- Provide distinct loading, error with retry, and empty states. An empty directory invites the first submission; no filter matches offers a clear-filters action. Never treat `[]` as an error.
- Use accessible labels, keyboard-operable controls, validation associations, and announced success/error status. Keep the layout usable on narrow and wide screens.
