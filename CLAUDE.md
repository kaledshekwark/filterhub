# FilterHub: full-stack water filter store

A demo store built for a water filter retail client, and a portfolio project for Khaled Alshekh Warak,
on the stack of a Full Stack job posting: **Next.js + ASP.NET Core + SQL Server**.

**Naming:** the product is **FilterHub**. It is separate from Khaled's older AquaPure store
(Flutter Web + PHP + MySQL), which stays as it is. Never use the name AquaPure in this repository;
the folder name `aquapure-fullstack` on disk is the only leftover and does not matter.
Every claim that will go on his CV must be backed by real code, tests and measurements here.

- Full spec (data model, API, auth, pages, targets): `docs/SPEC.md`
- Phases, tasks and gates: `docs/PHASES.md`. Work one phase at a time, in order.

## Stack

| Layer | Choice |
|---|---|
| Back end | ASP.NET Core 10 Web API (C# 14), controllers, .NET 10 SDK (10.0.405 installed) |
| Data | EF Core 10 + SQL Server 2025 (local instance on this PC), code-first migrations |
| Auth | JWT bearer (Microsoft.AspNetCore.Authentication.JwtBearer), rotating refresh tokens, role policies |
| Validation | FluentValidation |
| API docs | Built-in OpenAPI (`Microsoft.AspNetCore.OpenApi`) + Swagger UI at `/docs` |
| Images | SixLabors.ImageSharp (resize + WebP) |
| Back-end tests | xUnit, FluentAssertions or Shouldly, `WebApplicationFactory` integration tests on a real SQL Server test DB |
| Front end | Next.js (App Router, TypeScript), Tailwind CSS, TanStack Query, Zustand, React Hook Form + Zod, next-intl (ar RTL + en) |
| Front-end tests | Vitest or Jest + React Testing Library, Playwright E2E |
| CI | GitHub Actions (build, lint, all tests; SQL Server service container in CI) |

**Versions:** EF Core and every `Microsoft.EntityFrameworkCore.*` package must stay on **10.0.x**
(EF Core 11 needs .NET 11). Always pass `--version 10.0.*` or an exact 10.0.x when adding them.
Use the latest stable versions of everything else at the time you add it.

**No Docker on this PC.** Use the local SQL Server. Docker is used only inside GitHub Actions.

## Repository layout

```
aquapure-fullstack/
  CLAUDE.md
  docs/                      SPEC.md, PHASES.md, architecture + ERD diagrams
  api/
    FilterHub.slnx
    src/FilterHub.Api/            controllers, auth, middleware, Program.cs
    src/FilterHub.Application/    services, DTOs, validators, interfaces (no EF here)
    src/FilterHub.Domain/         entities, enums, domain rules (no dependencies)
    src/FilterHub.Infrastructure/ AppDbContext, configurations, migrations, seed, image storage
    tests/FilterHub.UnitTests/
    tests/FilterHub.IntegrationTests/
  web/                       Next.js app (src/app, src/lib/api.ts, e2e/ for Playwright)
  .github/workflows/ci.yml
```

Dependency direction: Api -> Application -> Domain; Infrastructure -> Application/Domain.
Controllers stay thin: validate, call a service, map the result. Business logic lives in services.

## Commands (Windows, run from the repo root unless noted)

```
dotnet build api/FilterHub.slnx
dotnet test api/FilterHub.slnx
dotnet run --project api/src/FilterHub.Api
dotnet ef migrations add <Name> --project api/src/FilterHub.Infrastructure --startup-project api/src/FilterHub.Api
dotnet ef database update --project api/src/FilterHub.Infrastructure --startup-project api/src/FilterHub.Api
cd web && npm run dev | npm run lint | npm test | npx playwright test
```

`dotnet-ef` 11.0.1 is installed globally and works with EF Core 10 projects.

## Database connection

- Local SQL Server 2025. Before the first migration, find the instance name
  (`sqlcmd -L`, SQL Server Configuration Manager, or try `localhost` and `localhost\SQLEXPRESS`)
  and ask the user if it is unclear. Use Windows authentication:
  `Server=<instance>;Database=FilterHub;Trusted_Connection=True;TrustServerCertificate=True`
- Integration tests use a separate database `FilterHub_Tests`, created and migrated by the test fixture,
  reset between tests (Respawn). Connection string comes from configuration/env, never hard-coded.
- Secrets (JWT signing key, connection strings) go in .NET user-secrets for development and environment
  variables elsewhere. Commit `appsettings.json` without secrets; `web/.env.example` documents front-end vars.

## Rules

- Every schema change goes through an EF Core migration committed to Git. Never edit the DB by hand.
- Money is `decimal(18,2)`, never float. Order lines store `UnitPrice` at order time.
- Every admin endpoint has an integration test proving it rejects anonymous users and the wrong role.
- Write tests in the same phase as the feature, not at the end.
- Errors return RFC 7807 `ProblemDetails` from one global handler; never leak stack traces.
- No raw SQL built from strings (`FromSqlRaw` with concatenation is forbidden). No `dangerouslySetInnerHTML` with user data.
- Never return password hashes or refresh tokens in API responses.
- Keep code, comments, commits and README in English. UI text in Arabic and English via next-intl.
- Conventional Commits (`feat(orders): price orders on the server`). Feature branches `feature/<name>`, merged via PR.
- Do not invent numbers for the README or CV: only report what you measured.

## How to work

1. Read the phase in `docs/PHASES.md`, list the tasks, then implement them in order.
2. After each task: build, run the relevant tests, fix failures before moving on.
3. At the end of a phase, run the full gate checklist for that phase and report: what was built,
   test counts, anything skipped and why, and the exact commands the user should run to see it working.
4. Stop at the gate. Do not start the next phase until the user asks.
5. Explain non-obvious decisions briefly in the report: the user must be able to defend every file in an interview.
