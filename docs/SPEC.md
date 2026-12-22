# FilterHub specification

## Goal

FilterHub is a demo store built for a water filter retail client: a water filter store with a public catalogue, a cart that turns into a server-priced order sent
through WhatsApp, and an admin panel. Arabic (RTL) and English.

## Scope

**Core (must be done):**
- Catalogue: categories and products with images, prices, specifications and time-limited offers.
- Search, filtering, sorting and pagination.
- Cart, then an order priced on the server, saved with a number, then opened in WhatsApp as a ready message.
- Admin panel for products, categories, banners, orders, settings and users.
- Roles: **Admin** manages everything; **Editor** manages products, content and orders, but not users or settings.
- Image upload with resize and conversion to WebP.
- Arabic with RTL, and English.

**Extras (only after Phase 4 gate):** GraphQL read API for products (Hot Chocolate), customer accounts
with order history, output caching for the product list, simple order statistics.

## Data model (EF Core, SQL Server)

| Table | Main columns | Indexes and constraints |
|---|---|---|
| Users | Name, Email, PasswordHash, Role (Admin/Editor), FailedLogins, LockedUntil, CreatedAt | Email unique |
| RefreshTokens | UserId, TokenHash, ExpiresAt, RevokedAt, ReplacedByTokenHash, CreatedAt | UserId; TokenHash unique |
| Categories | NameAr, NameEn, Slug, SortOrder | Slug unique |
| Products | CategoryId, NameAr, NameEn, Slug, DescriptionAr, DescriptionEn, Specs (JSON), Price, OfferPrice, OfferEndsAt, Stock, IsActive, CreatedAt, UpdatedAt | Slug unique; (CategoryId, IsActive); index on NameAr and NameEn for search |
| ProductImages | ProductId, Url, Width, Height, SortOrder | ProductId |
| Banners | TitleAr, TitleEn, ImageUrl, Link, StartsAt, EndsAt | (StartsAt, EndsAt) |
| Orders | Number, CustomerName, Phone, Address, Notes, Total, Status, CreatedAt | Number unique; (Status, CreatedAt) |
| OrderItems | OrderId, ProductId, ProductName, Quantity, UnitPrice | OrderId |
| Settings | Key, Value | Key unique |

- Money columns: `decimal(18,2)`. Currency: Syrian pound (SYP, shown as "ل.س" in Arabic).
- Order status enum: New, Confirmed, Delivered, Cancelled (stored as string).
- Order number: human-readable and unique, e.g. `FH-20261220-0001`.
- Seed (idempotent, dev only): 1 Admin, 1 Editor, 5 categories, about 5,000 demo products for performance tests,
  setting `WhatsAppNumber`. Demo credentials documented in README; passwords come from configuration.

## API

All routes under `/api`. Every route declares who may call it; every protected route has a test that
proves it rejects unauthorised callers.

| Route | Purpose | Who |
|---|---|---|
| POST /api/auth/login | Log in; returns access token, sets refresh cookie | Anyone (rate limited) |
| POST /api/auth/refresh | Rotate refresh token, return new access token | Holder of a valid refresh cookie |
| POST /api/auth/logout | Revoke refresh token, clear cookie | Signed-in user |
| GET /api/products | List with search (`q`), `categorySlug`, `minPrice`, `maxPrice`, `sort` (newest, price_asc, price_desc, name), `page`, `pageSize` | Anyone |
| GET /api/products/{slug} | Product details | Anyone |
| GET /api/categories | Categories | Anyone |
| GET /api/banners/active | Banners active now | Anyone |
| POST /api/orders | Create an order priced on the server; returns order number and WhatsApp link | Anyone (rate limited) |
| GET /api/admin/orders | Orders, filter by status, paged | Admin, Editor |
| PATCH /api/admin/orders/{id}/status | Change order status | Admin, Editor |
| POST, PUT, DELETE /api/admin/products | Manage products | Admin, Editor |
| POST, PUT, DELETE /api/admin/categories | Manage categories | Admin, Editor |
| POST, PUT, DELETE /api/admin/banners | Manage banners | Admin, Editor |
| POST /api/admin/media | Upload image, resize, convert to WebP | Admin, Editor |
| GET, PUT /api/admin/settings | Settings, including the WhatsApp number | Admin only |
| GET, POST, PATCH /api/admin/users | Users and roles | Admin only |
| GET /health | Liveness + database check (ASP.NET Core health checks) | Anyone |

- **OpenAPI:** document at `/openapi/v1.json`, Swagger UI at `/docs` with a Bearer "Authorize" button.
  Every request/response DTO appears in the schema.
- **Errors:** RFC 7807 ProblemDetails from a global exception handler; validation errors as `ValidationProblemDetails`.
- **Pagination:** `page` (from 1) and `pageSize` (max 50); response `{ items, total, page, pageSize }`.
- **Orders:** the client sends only product ids and quantities; the server reads current prices
  (offer price if `OfferEndsAt` is in the future), checks stock and `IsActive`, computes the total in one transaction,
  and builds `https://wa.me/<number>?text=<url-encoded summary>`.

## Authentication and security

- **Access token:** JWT, 15 minutes, sent in the `Authorization: Bearer` header. Claims: sub, email, role.
- **Refresh token:** random 64 bytes, valid 7 days, stored only as a SHA-256 hash, rotated on every refresh
  (old one revoked, reuse of a revoked token revokes the whole chain), revoked on logout and password change.
- **Browser:** refresh token in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie scoped to `/api/auth`; never in localStorage.
- **RBAC:** authorization policies `AdminOnly` and `AdminOrEditor`, applied with `[Authorize(Policy = ...)]` on every admin controller.
- **Passwords:** `PasswordHasher<User>` from ASP.NET Core Identity (PBKDF2). Never returned.
- **Lockout:** after 5 failed logins, locked for 15 minutes.
- **Rate limiting:** built-in ASP.NET Core rate limiter on login and order creation.
- **Validation:** FluentValidation on every request DTO; unknown JSON properties rejected
  (`JsonUnmappedMemberHandling.Disallow`).
- **Headers and CORS:** security headers middleware (X-Content-Type-Options, X-Frame-Options, Referrer-Policy, CSP for the API),
  HTTPS redirection and HSTS outside development, CORS limited to the front-end origin.
- **SQL injection:** EF Core parameterised queries only.

## Front end (web/)

| Page | Rendering | Notes |
|---|---|---|
| Home | SSR with ISR (revalidate 60 s) | Banners and offers |
| Category and search | SSR from URL search params | Filters, sort and page kept in the URL |
| Product | Static with ISR | `next/image`, SEO metadata |
| Cart and checkout | CSR | Zustand cart persisted to localStorage |
| Login | CSR | Receives access token; refresh stays in the cookie |
| Admin panel | CSR, protected by middleware | TanStack Query for fetching, mutations and cache |

- Server data in TanStack Query; UI state (cart, language) in Zustand.
- One API client `src/lib/api.ts` adds the access token; on 401 it refreshes once, then retries.
- Forms: React Hook Form + Zod, error messages in Arabic and English.
- i18n: next-intl, `dir="rtl"` for Arabic, IBM Plex Sans Arabic font.
- Accessibility: alt text on every image, full keyboard navigation in the admin panel.

## Tests

| Type | Tool | Covers | Target |
|---|---|---|---|
| Unit | xUnit | Order pricing, expired offers, lockout, token rotation, slug generation, validators | 80% line coverage of Application services |
| Integration | xUnit + WebApplicationFactory + SQL Server test DB | Login, refresh, logout, create order, Editor rejected on Admin routes, no-token rejected | Every route in the API table |
| Component | React Testing Library | Cart, product form | Components with logic |
| E2E | Playwright | Browse, add to cart, place order; admin logs in and edits a product | 2 full scenarios |

All tests run in GitHub Actions on every pull request; merging is blocked when a test fails.
Coverage report (coverlet) generated on every run, badge in README.

## Performance targets

| Target | How to measure | How to reach it |
|---|---|---|
| Lighthouse Performance >= 90 on the product page (mobile) | Lighthouse in Chrome | ISR, next/image, WebP, code splitting |
| GET /api/products < 200 ms with 5,000 products | Request timing middleware/log | Indexes, pagination, projection to DTOs, `AsNoTracking` |
| No N+1 queries | EF Core SQL logging | Projections, `Include` only where needed |
| Product image < 150 KB | Chrome Network tab | Resize + WebP on upload |

Record each measurement before and after optimisation; the difference goes in the README.

## Git, CI and deployment

- Branches: `main` (deployed), `feature/<name>` per feature, merge through pull requests.
- CI (GitHub Actions): restore, build, `dotnet test` with a SQL Server service container
  (`mcr.microsoft.com/mssql/server`), front-end lint, tests and build, Playwright.
- Deployment (decided in Phase 4): front end on Vercel; API as a container (Dockerfile built in CI)
  on a host that runs .NET, with a managed SQL Server or the same server. Apply migrations with an
  EF Core migration bundle before starting the new version, then check `/health`.
- Planning: one GitHub issue per day of `docs/PHASES.md`, closed by its PR; GitHub Projects board.

## README must contain

One-line description, live link and Swagger link; architecture and ERD diagrams; local setup steps
and demo admin account; CI and coverage badges; performance before/after; screenshots in Arabic and English.
