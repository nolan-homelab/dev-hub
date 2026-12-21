# Dev Hub Stack Standards

These rules are mandatory for all code in `/srv/dev-hub`.

## Backend (.NET 10)

- Use ASP.NET Core Minimal APIs.
- Use `async`/`await` everywhere I/O occurs.
- Enable nullable reference types.
- Prefer clean DTO records over mutable classes.
- Avoid bloated abstractions. Keep services small, explicit, and purpose-built.

## Frontend (Angular 19+)

- Use standalone components only. Do not introduce NgModules.
- Use Angular Signals (`signal()`, `computed()`) for all reactive state.
- Use built-in control flow (`@if`, `@for`, `@switch`). Do not use `*ngIf` / `*ngFor`.
- Use Tailwind CSS for all styling.

## UI Design Tokens

Dark-mode Mission Control aesthetic:

| Token | Class |
| --- | --- |
| Page background | `bg-zinc-950` |
| Cards / panels | `bg-zinc-900/80` |
| Borders | `border-zinc-800` |
| Primary text | `text-zinc-100` |
| Accents | `emerald-500` |

Do not add custom ad-hoc CSS files unless strictly necessary. Prefer Tailwind utility classes.
