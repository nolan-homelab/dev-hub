# Constitution: ASP.NET Core Minimal API

API and backend services for Dev Hub workspaces. Extends the .NET service rules in
`dotnet-service.md` where applicable.

## Dev Hub stack (mandatory)

All API code MUST follow [STACK.md](../STACK.md): .NET 10, minimal APIs (not controller
templates unless already present in the project), `async`/`await` for I/O, nullable reference
types, DTO records, small explicit services.

## I. Boundaries

- One host project per API (`Program.cs` is composition only: services, middleware, maps).
- Business logic lives in dedicated services or handlers, not in route delegates beyond binding
  and mapping.
- DTOs are immutable records in `Models/` or feature folders; no anemic mutable entity graphs in
  the API layer.
- Cross-cutting: auth, SignalR, MCP stdio hosts each get a focused extension or small service.

## II. HTTP and contracts

- Routes are explicit minimal API maps with named endpoints where OpenAPI is used.
- Errors use RFC 9457 Problem Details with stable `type` or error codes and `traceId`.
- Never return stack traces or raw exception messages to clients.
- Validate input at the boundary; return 400 with field-level errors when validation fails.
- Version breaking contract changes explicitly; document consumer impact in the feature spec.

## III. Security

- Treat every request as untrusted until authenticated and authorized when auth is enabled.
- Secrets only from configuration, Key Vault references, or environment at runtime—not in source.
- CORS: explicit allowed origins only; no wildcard in production configurations.
- Log authentication failures without leaking secrets or tokens.

## IV. Async, cancellation, resources

- Accept `CancellationToken` on all I/O paths; link to `HttpContext.RequestAborted` in HTTP code.
- `ConfigureAwait(false)` in library code; follow project convention in app code.
- Background work uses `IHostedService` or `BackgroundService`, not fire-and-forget on requests.
- Configure reasonable request timeouts for long-running endpoints.

## V. Data integrity

- Writes should be idempotent when retries are possible; document the idempotency key.
- Prefer single round-trips; avoid read-modify-write races without concurrency control.
- Partial failures must not leave inconsistent user-visible state without detection.

## VI. Observability

- Structured logging for request boundaries, downstream failures, and background job outcomes.
- Do not log PII, secrets, or full payloads of sensitive data.
- Metrics and traces must not use high-cardinality tags (user ids, free text).

## VII. Testing

- Unit-test decision branches in services and validators.
- Integration tests for critical HTTP paths when the project already has a test project.
- Use test doubles for external systems; no production connections in tests.

## VIII. Dependencies and packages

- Stable package versions only; no prerelease without an approved exception in the decision log.
- Prefer framework and shared packages already referenced by the solution.
- New dependencies require a recorded decision (see governance decision guide).

## IX. Failure handling

- Operational outcomes use explicit result types or exceptions mapped once to Problem Details.
- No empty catch blocks; no swallowed exceptions without logging and a defined response.
- Client disconnects must not be logged as server errors.

## X. Workflow alignment

- Feature work follows `.dev-hub/phases/` artifacts and the active sprint in `03-sprints.md`.
- Scope changes update `01-spec.md` and decisions before implementation continues.