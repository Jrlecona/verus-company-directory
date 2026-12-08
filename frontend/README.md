# Verus frontend

Standalone Angular app with strict TypeScript and template checking. Requires Node.js `^22.22.3`, `^24.15.0`, or `>=26.0.0` and npm (lockfile included).

From `/frontend`:

```sh
npm ci
npm start
npm test
npm run build
```

Open `http://localhost:4200`. Start the API from the repository root with `dotnet run --project backend/Verus.Companies.Api`. Configure the API base URL in `src/environments/environment.ts`; its default is `http://localhost:5000/api`, permitted by the backend CORS policy.

Submission preserves backend validation messages. Directory filters debounce for 300 ms, cancel stale requests, and refresh after successful creation. Name, domain, and search filters combine on the server; scores appear for searches. In-memory companies disappear when the backend restarts.

`npm test` runs Angular TestBed acceptance tests with Vitest and jsdom. See the [repository README](../README.md) for architecture, API examples, and the definition-of-done audit.
