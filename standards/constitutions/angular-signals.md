# Constitution: Angular Signals SPA

Frontend features for Dev Hub workspaces (Mission Control and child SPAs).

## Dev Hub stack (mandatory)

All UI code MUST follow [STACK.md](../STACK.md): Angular 19+, standalone components only, signals
for reactive state, built-in control flow (`@if`, `@for`, `@switch`), Tailwind utilities, Mission
Control tokens (`bg-zinc-950`, `bg-zinc-900/80`, `border-zinc-800`, `text-zinc-100`,
`emerald-500` accents). Avoid extra global CSS files.

## I. Structure

- Feature code under `src/app/<feature>/` or existing app layout; do not introduce NgModules.
- Smart (routed) components orchestrate; presentational components take `input()` / `output()` only.
- Presentational components MUST NOT inject stores, HTTP, or router unless they are explicitly
  smart containers in `pages/`.
- Keep components small; split when TypeScript or template grows hard to review.

## II. Angular style

- Use `inject()` for dependencies; group injections before methods.
- Selectors use the app prefix already configured in `angular.json`.
- Strict TypeScript and template checking; no `any`, no `@ts-ignore` without justification.
- Prefer `computed()` for derived UI state; avoid redundant imperative subscriptions.
- Use `OnPush` change detection where components are presentational or signal-driven.

## III. State and data

- Signals (`signal`, `computed`, `effect` sparingly) are the default for component and local
  feature state.
- HTTP via `HttpClient` or project API wrappers; map to signals in smart components or small
  services.
- Handle loading, empty, and error states explicitly in templates with `@if`.

## IV. Templates and a11y

- Use built-in control flow only; no structural directives from legacy patterns.
- Buttons and links need discernible text or `aria-label` where icon-only.
- Form controls need associated labels or `aria` attributes.
- Keyboard focus order must remain logical after dynamic UI changes.

## V. Styling

- Tailwind utilities first; match Mission Control dark panels and borders.
- Do not introduce parallel design systems or CSS frameworks.
- Responsive layout with Tailwind breakpoints; test at least desktop and narrow widths for
  Mission Control panels.

## VI. Routing

- Lazy load feature routes with `loadComponent` / `loadChildren` when adding large features.
- Route guards for auth only when the app already uses auth; do not invent auth flows without
  spec approval.

## VII. Testing

- Use the project's existing test runner (Karma/Jest/Vitest per repo setup).
- Test signal-driven logic and critical template branches.
- Do not snapshot entire DOM trees unless the project already does; prefer behavior assertions.

## VIII. API integration

- DTO types mirror backend contracts; handle null-safe fields.
- Surface API errors in UI copy suitable for operators, not raw JSON errors.

## IX. Performance

- Avoid unnecessary `effect()` loops and repeated HTTP calls without deduplication.
- Large lists use track-by in `@for` with stable keys.

## X. Dependencies

- Stable npm versions; align major versions with `package.json` already in the repo.
- New UI libraries require a decision log entry per governance rules.

## XI. Workflow

- Implement only tasks in the current sprint section of `03-sprints.md`.
- UI changes that alter operator workflows must be reflected in `01-spec.md` acceptance criteria.