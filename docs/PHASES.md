# Phases

Ten working days in four phases. Do not start a phase before the previous gate passes.
If time runs short, drop extras, never tests.

To start a phase in Claude Code, the user types: `Implement Phase N from docs/PHASES.md`.

---

## Rename to FilterHub (do this first, before continuing any phase)

The project was started under the name AquaPure. Rename it everywhere to **FilterHub**:
- Solution `api/AquaPure.slnx` -> `api/FilterHub.slnx`; every project folder, `.csproj`, namespace, `using`,
  `RootNamespace` and assembly name `AquaPure.*` -> `FilterHub.*`; test projects too.
- Migrations: keep the existing migration, only change its namespace; the model snapshot must still match.
- Database names: `AquaPure` -> `FilterHub`, `AquaPure_Tests` -> `FilterHub_Tests`. Update the user-secrets
  connection string and the test settings, then apply the migration to the new database. Leave the old
  `AquaPure` databases alone and tell the user they can drop them.
- Demo accounts `@aquapure.local` -> `@filterhub.local`; JWT issuer/audience, cookie names, OpenAPI title, README,
  CI workflow, `web/` package name and page titles.
- Search the whole repository (excluding bin/obj/node_modules) for `AquaPure` and `aquapure` until nothing is left
  except the folder name on disk.
- `dotnet build` and `dotnet test` must be green afterwards. Commit as `refactor: rename project to FilterHub`.

---

## Phase 1: Foundation and back-end core (days 1 to 3)

**Day 1: repository and database**
- `git init`, `.gitignore` (dotnet + node), `.editorconfig`, README skeleton.
- Create `api/FilterHub.slnx` with the four src projects and two test projects from CLAUDE.md, wired with references.
- Add EF Core 10 (SqlServer, Design), `AppDbContext`, entity configurations for all 9 tables in docs/SPEC.md
  (keys, lengths, `decimal(18,2)`, unique indexes, composite indexes).
- Find the local SQL Server instance, store the connection string in user-secrets, create migration `InitialCreate`,
  apply it, confirm the tables exist.
- `GET /health` with a database check. OpenAPI document + Swagger UI at `/docs`.
- Scaffold `web/` with `create-next-app` (TypeScript, App Router, Tailwind, ESLint, src dir).
- GitHub Actions `ci.yml`: build + test the API, lint + build the web app.

**Day 2: authentication**
- Users, `PasswordHasher<User>`, login with lockout (5 failures, 15 minutes).
- JWT access token (15 min) and refresh token rotation with hashed storage, HttpOnly cookie, logout, reuse detection.
- Rate limiter on login. Global ProblemDetails handler. FluentValidation wiring.
- Unit tests for lockout, token rotation and reuse detection.

**Day 3: RBAC and integration tests**
- Policies `AdminOnly` and `AdminOrEditor`; admin users endpoints.
- Integration test project: `WebApplicationFactory`, `FilterHub_Tests` database migrated once, Respawn between tests,
  helpers to get tokens for Admin and Editor.
- Integration tests: login success and failure, lockout, refresh, logout, no-token 401, Editor 403 on Admin routes.
- Swagger "Authorize" button works with a Bearer token.

**Gate 1:** `dotnet build` and `dotnet test` green locally and in CI; migration applies on an empty database;
Swagger shows auth and users routes; every admin route so far has a rejection test.

---

## Phase 2: Catalogue and orders (days 4 and 5)

**Day 4: catalogue**
- Categories, products (with images and specs), banners: public read endpoints and admin CRUD.
- Search, filters, sort and pagination as in docs/SPEC.md, projected to DTOs with `AsNoTracking`.
- `POST /api/admin/media`: ImageSharp resize (max 1200 px wide) and WebP; files stored under a configurable folder
  served as static files; `ProductImages` rows with width and height.
- Idempotent seed: Admin, Editor, 5 categories, about 5,000 products, `WhatsAppNumber` setting.
- Measure `GET /api/products` time before tuning, then after indexes; record both numbers.

**Day 5: orders**
- `POST /api/orders`: server pricing (offers), stock and active checks, transaction, order number, WhatsApp link.
- Admin orders list with status filter, status change. Settings endpoints (Admin only).
- Rate limiter on order creation.
- Unit tests for pricing and expired offers; integration tests for order creation and every admin route.

**Gate 2:** all routes from the API table exist, are documented in Swagger and have tests; seed runs on an empty DB;
products list under 200 ms on 5,000 products (record the number).

---

## Phase 3: Front end (days 6 to 8)

**Day 6: store pages**
- next-intl with `ar` (RTL, default) and `en`; IBM Plex Sans Arabic; layout, header, footer.
- Home (ISR 60 s, banners, offers), category and search (SSR from URL params), product page (ISR, `next/image`, metadata).
- `src/lib/api.ts` typed client; server components fetch from the API.

**Day 7: cart and checkout**
- Zustand cart persisted to localStorage; checkout form (React Hook Form + Zod); submit to `POST /api/orders`;
  open the returned WhatsApp link; confirmation page with the order number.
- Component tests for the cart.

**Day 8: admin panel**
- Login page, access token in memory, refresh through the cookie, 401 refresh-and-retry in `api.ts`.
- Middleware protecting `/admin`. Products and categories management with TanStack Query and forms, image upload.
- Component test for the product form.

**Gate 3:** a visitor can browse in Arabic and English, add to the cart and place an order that opens WhatsApp;
Admin and Editor can manage products and categories; lint and tests green.

---

## Phase 4: Finish, measure, ship (days 9 and 10)

**Day 9**
- Admin: orders, banners, settings (Admin only), users (Admin only).
- Playwright: (1) browse, add to cart, place order; (2) admin login and edit a product. Run them in CI.

**Day 10**
- Lighthouse on the product page (mobile) before and after tuning; record numbers.
- README complete (see docs/SPEC.md), architecture and ERD diagrams in `docs/`.
- Dockerfile for the API (built in CI), deployment plan agreed with the user, then deploy and check `/health`.
- Draft the CV bullets with the measured numbers only.

**Gate 4 (ready for the CV):** public repo with full README; front end and API deployed and reachable;
Swagger usable; migrations and seed work on an empty database; every admin route has a rejection test;
CI green on `main`; performance before/after in README; Arabic RTL and English both work.
