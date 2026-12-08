# Repository rules

- Follow Spec-Driven Development (SDD). The five documents in `/specs` define the implementation contract. Keep them consistent with approved architectural changes.
- This phase is documentation only. Do not create C# or Angular implementation code until explicitly requested.
- Use .NET 10 with target framework `net10.0` for all backend projects.
- Enforce Clean Architecture layers: `Domain` → `Application` → `Infrastructure` → `Api`. This is the conceptual layer order; compile-time dependencies point inward: Application depends on Domain, Infrastructure implements Application abstractions, and Api is the composition root. Domain has no dependency on outer layers.
- Keep controllers thin: HTTP binding, delegation, and response mapping only. Put business logic and validation orchestration in Application services and domain invariants in Domain.
- Use DTOs declared as C# `record` types for all external request and response contracts. Never expose domain entities directly.
- Use `async/await` across application, persistence, and HTTP boundaries; propagate cancellation tokens. Avoid blocking waits and sync-over-async.
- Use structured logging through `ILogger<T>` with message templates and named properties. Do not log sensitive request data.
- Build the frontend with Angular standalone components, strict TypeScript, typed API contracts, and reactive forms.
- Implement and verify the acceptance criteria in `specs/05-testing-dod.md` before declaring implementation complete.
