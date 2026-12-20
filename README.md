# FilterHub

A water filter store: public catalogue in Arabic (RTL) and English, a cart that becomes a server-priced
order sent through WhatsApp, and an admin panel. Built with **Next.js + ASP.NET Core 10 + SQL Server**.

> Work in progress. Live link, Swagger link, badges, screenshots and measured performance numbers are added
> as each phase is finished (see [docs/PHASES.md](docs/PHASES.md)). No number appears here before it is measured.

## Architecture

```
web/  Next.js (App Router, TypeScript)  ──HTTP/JSON──►  api/  ASP.NET Core 10 Web API  ──EF Core 10──►  SQL Server
```

| Project | Role |
|---|---|
| `FilterHub.Domain` | Entities, enums and domain rules (lockout, current price). No dependencies. |
| `FilterHub.Application` | Services, DTOs, validators, repository interfaces. No EF Core. |
| `FilterHub.Infrastructure` | `AppDbContext`, entity configurations, migrations, repositories, seed. |
| `FilterHub.Api` | Controllers, JWT auth, policies, middleware, OpenAPI/Swagger, rate limiting. |

Diagrams (architecture, ERD): _coming in Phase 4._

## Local setup

Prerequisites: .NET 10 SDK, Node.js 24, a local SQL Server (Windows authentication).

```powershell
# 1. Secrets (once). The signing key must be at least 32 characters.
cd api/src/FilterHub.Api
dotnet user-secrets set "ConnectionStrings:FilterHub" "Server=localhost;Database=FilterHub;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:SigningKey" "<random string, 32+ characters>"
dotnet user-secrets set "Seed:AdminPassword" "<password for admin@filterhub.local>"
dotnet user-secrets set "Seed:EditorPassword" "<password for editor@filterhub.local>"
cd ../../..

# 2. Database
dotnet ef database update --project api/src/FilterHub.Infrastructure --startup-project api/src/FilterHub.Api

# 3. Run the API (Swagger UI at http://localhost:5217/docs, health at /health)
dotnet run --project api/src/FilterHub.Api

# 4. Tests (integration tests use the FilterHub_Tests database, created automatically)
dotnet test api/FilterHub.slnx

# 5. Front end
cd web; npm install; npm run dev
```

Demo accounts (development only): `admin@filterhub.local` (Admin) and `editor@filterhub.local` (Editor),
with the passwords you set in user-secrets.

To change those passwords later, stop the API, set new values (8+ characters, with a letter and a digit), then
run the reset command. It also clears a lockout and signs out old sessions.

```powershell
dotnet user-secrets set "Seed:AdminPassword" '<new password>' --project api/src/FilterHub.Api
dotnet user-secrets set "Seed:EditorPassword" '<new password>' --project api/src/FilterHub.Api
dotnet run --project api/src/FilterHub.Api -- reset-dev-passwords
```

## Security highlights

- JWT access tokens (15 min) + rotating refresh tokens (7 days) stored only as SHA-256 hashes, in an
  `HttpOnly`, `Secure`, `SameSite=Strict` cookie scoped to `/api/auth`. Reusing a rotated token revokes its whole chain.
- Lockout after 5 failed logins for 15 minutes; rate limiting on login.
- Role policies `AdminOnly` and `AdminOrEditor`; every admin route has tests proving it rejects anonymous callers and the wrong role.
- RFC 7807 ProblemDetails from one global handler; no stack traces leak.
- FluentValidation on every request; unknown JSON properties are rejected.
