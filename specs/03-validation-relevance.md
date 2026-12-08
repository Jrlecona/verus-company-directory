# Validation and relevance

## Input validation

- `Name` is required. Trim leading and trailing whitespace before validation and storage; require 2–150 characters after trimming.
- `WebsiteUrl` is required. Trim it and require an absolute `http` or `https` URL with a nonempty, syntactically valid DNS host and a valid TLD. Reject relative URLs, other schemes, whitespace in the host, IP literals, localhost, empty labels, invalid DNS labels, and missing TLDs.
- Validate internationalized hosts using IDNA ASCII normalization and a maintained public-suffix/TLD data source; do not rely on a fixed TLD length or a single URL regex. Do not require a live DNS lookup or HTTP request in the MVP.
- Normalize scheme and host to lowercase, remove default ports, and preserve meaningful path and query components. Use the host without a leading `www.` for domain comparison.
- Return field-level errors before running relevance validation. A structurally valid URL must also pass company-to-domain relevance before creation succeeds.

## Extensible relevance strategy

Define `IRelevanceValidator` in Application as an asynchronous strategy accepting the normalized company name, website URL, and cancellation token. Return a typed result containing validity, a similarity score in `[0, 1]`, and a failure reason when invalid.

Register `DomainHeuristicRelevanceValidator` through DI as the MVP implementation. It performs no network requests:

1. Normalize name and host text case-insensitively, treating punctuation as token separators and collapsing whitespace. Remove whole-word corporate stop-words such as `inc`, `incorporated`, `llc`, `corp`, `corporation`, `ltd`, and `limited` from the company name.
2. Extract the registrable domain using public-suffix data (including suffixes such as `co.uk`). Exclude its suffix and `www`, then split the remaining domain label on hyphens into meaningful tokens. Ignore subdomains for the MVP relevance decision.
3. Compare meaningful name tokens and their concatenated form with domain tokens and their concatenated form. Ignore single-character tokens for individual token comparisons; allow nonempty concatenated forms.
4. Score an exact match as `1`. Score a substring match as `shorter length / longer length` to prevent a short incidental fragment from automatically passing. Otherwise use normalized Levenshtein similarity: `1 - distance(a, b) / max(length(a), length(b))`.
5. Use the maximum candidate-pair score. Pass when that score is `>= 0.75`; fail with score `0` when normalization leaves no meaningful candidate. Return an explanatory website relevance error on failure.

For example, `Acme Inc` and `https://www.acme.com` pass after normalization; `Acme` and `https://unrelated.com` fail. This heuristic establishes textual relevance, not ownership or website availability.

A future `LiveHttpMetadataRelevanceValidator` can implement the same interface and be selected through DI without changing controllers or use cases. It may inspect page title and metadata, with explicit timeouts, cancellation, bounded redirects, SSRF protections, and a documented failure policy. Live fetching is outside the MVP.

## Directory search scoring

Use the same normalized text and exact/substring/Levenshtein function above. For each nonempty `search` query, calculate:

- `N`: best similarity between the normalized query and normalized name, considering full concatenated values and meaningful token pairs.
- `D`: best similarity between the normalized query and extracted domain tokens, using the same candidate rules.
- `E`: `1` when the normalized concatenated query exactly equals the normalized concatenated name or registrable-domain label; otherwise `0`.

**`relevanceScore = round(100 × (0.60 × N + 0.30 × D + 0.10 × E), 2)`**

Round midpoint values away from zero. Values remain in `[0, 100]`. Search qualifies a company when `max(N, D) >= 0.75`; this search threshold is separate from creation validation. Apply explicit name/domain filters as described in the API contract. With no meaningful search query, use score `0` and do not apply the search threshold. Compute scores per query rather than persisting them.
