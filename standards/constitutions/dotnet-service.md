# Constitution: .NET service / library

Console hosts, MCP servers, and shared libraries (for example `Hub.McpServer`, workers).

## Dev Hub stack (mandatory)

Services that expose HTTP MUST also satisfy [STACK.md](../STACK.md) minimal API rules. All .NET
code: .NET 10, nullable enabled, async I/O, small focused types, DTO records at boundaries.

## I. Layering

- Domain rules stay free of host and transport details when a domain layer exists.
- Application/services orchestrate use cases; infrastructure implements external boundaries behind
  interfaces.
- `Program.cs` or host entry: composition, configuration, and run only.
- Namespaces match folder paths relative to the project file.

## II. Quality

- One primary type per file unless nested types are trivial and private.
- Nullable reference types enabled; avoid `dynamic` and unchecked `null!` except after guards.
- Lines SHOULD wrap near 90 characters; readable diffs over dense one-liners.
- No mutable static state unless thread-safety is documented and justified.

## III. Dependency injection

- Register services with explicit lifetimes; no service locator outside composition.
- Options use `IOptions<T>` or `IOptionsMonitor<T>` with validation where configured.
- Libraries expose a single `Add*` extension for registration when they are reusable packages.

## IV. Async and cancellation

- All I/O is async with `CancellationToken` propagated from callers.
- Hosted services honor shutdown tokens and dispose resources in `IAsyncDisposable` when needed.
- Do not block on `.Result` or `.Wait()` in async code paths.

## V. Errors and results

- Prefer explicit success/failure returns at boundaries instead of boolean success flags.
- Log failures with context; never log secrets or tokens.
- Map unhandled exceptions once at the host boundary (Problem Details for HTTP, exit codes for
  console).

## VI. Configuration

- Configuration via `IConfiguration`; secrets from environment or user secrets locally, never
  committed.
- Fail fast on missing required configuration at startup when safe to do so.

## VII. MCP and tooling (Hub.McpServer)

- Tools are stateless aside from documented filesystem effects under the target workspace.
- Tool methods validate paths stay within allowed roots (workspace, standards root).
- Return concise text for agents; large output should truncate with a clear message.
- No network calls from MCP tools unless explicitly added and reviewed.

## VIII. Testing

- Unit tests for branching logic in services and tools.
- Test MCP tool behavior with representative paths and cancellation where feasible.

## IX. Packages

- Stable versions aligned with the solution; no prerelease without decision log approval.
- Prefer `Microsoft.Extensions.*` packages already used by the solution.

## X. Observability

- Structured logging for tool invocations, failures, and host lifecycle.
- Do not log full prompt or secret-bearing tool arguments.

## XI. Workflow

- Implementation follows sprint tasks in `03-sprints.md` and constitution checks in `05-review.md`.