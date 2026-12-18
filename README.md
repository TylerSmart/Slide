<p align="center">
  <img src="docs/branding/social-banner-1280x640.svg" alt="Slide — Self-hosted Kanban boards, work-item hierarchy & automated workflows" width="100%" />
</p>

# Slide (.NET 10 + Angular 22)

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Publish Docker](https://github.com/TylerSmart/Slide/actions/workflows/docker-publish.yml/badge.svg)](https://github.com/TylerSmart/Slide/actions/workflows/docker-publish.yml)

**Slide** is a self-hostable Kanban application built on **FullStackTemplate** with **ASP.NET Core 10**, **Entity Framework Core (SQL Server)**, and **Angular 22 (Material 3)**. It inherits persistent authentication (local JWT + external OIDC/SSO with JWKS validation), account settings, Personal Access Tokens & an embedded MCP server, database-persisted Material 3 theming, installable PWA support, Web Push notifications, automatic database migrations, entity auditing, and multi-arch Docker packaging out of the box.

> [!IMPORTANT]
> **Downstream Fork of FullStackTemplate:**
> Slide keeps generic `App.*` project folders/namespaces intact while isolating branding in `Client/src/app/app.branding.ts`, `API/appsettings*.json`, and `docker-compose.yml` so upstream template improvements merge cleanly via `.\scripts\merge-template.ps1`.

---

## Platform Foundations ("The Bones")

- **Authentication, Resilience & Single Sign-On (SSO / OIDC)**:
  - Local email/password registration & login with PBKDF2-SHA256 password hashing and persistent JWT sessions resilient across API restarts.
  - External OIDC / OAuth 2.0 support (Google, Authentik, Keycloak, Microsoft Entra ID) with JWKS/discovery cryptographic token validation via `DualBearerAuthenticationHandler`.
  - Self-service **Account Settings Dialog** for updating username, email, and password (including setting a password on external-only accounts).
- **Personal Access Tokens & Embedded MCP Server (`/api/mcp`)**:
  - Manage SHA-256 hashed `pat_...` tokens from Account Settings with expiration and revocation controls.
  - Stateless Streamable HTTP Model Context Protocol server (`ModelContextProtocol.AspNetCore`) authenticated via `PersonalAccessTokenAuthenticationHandler`.
- **Installable Progressive Web App (PWA)**:
  - Angular Service Worker (`@angular/service-worker`), `site.webmanifest`, `SpaHosting` no-cache headers for SW control files, and a cross-platform install prompt dialog.
- **Clean Architecture & EF Core Data Layer**:
  - Generic `App.*` layout (`API/`, `Client/`, `Core/`, `Data/`, `Infrastructure/`, `Tests/`, `App.slnx`).
  - Automatic startup database creation & schema migration (`db.Database.Migrate()`).
  - Automatic `CreatedAt`/`CreatedBy`/`ModifiedAt`/`ModifiedBy` auditing via `IAuditable` and `AuditSaveChangesInterceptor`.
- **Database-Synced Material 3 Theming**:
  - Light, Dark, and System theme modes with a live **Theme Customizer Dialog** supporting custom primary/secondary/tertiary color palettes and typography persisted to `User.ThemeSettings` and `localStorage`.
- **Unified Single-Container Deployment**:
  - Multi-stage, native-platform cross-compiling `Dockerfile` (`$BUILDPLATFORM` + `ARG TARGETARCH`) publishing multi-arch (`linux/amd64`, `linux/arm64`) images to GitHub Container Registry (GHCR).
- **Developer Experience, AI Workflows & Quality Gates**:
  - Pre-commit hooks via Husky + `lint-staged` running ESLint, Prettier, and CSharpier automatically.
  - Standardized AI agent rules (`.agents/rules/`) and two-phase planning/execution skills (`plan-phase` & `execute-phase`).
  - Local SQL Server Docker container orchestration (`scripts/ensure-local-infra.ps1`).

---

## Tech Stack

| Layer          | Technology                                                                                                               |
| -------------- | ------------------------------------------------------------------------------------------------------------------------ |
| **Frontend**   | [Angular 22](https://angular.dev/), TypeScript, Angular Material 3, Signals, PWA Service Worker                          |
| **Backend**    | [ASP.NET Core 10](https://dotnet.microsoft.com/), [Scalar](https://scalar.com/) OpenAPI, MCP Server, Serilog             |
| **Data & ORM** | [Microsoft SQL Server 2022](https://www.microsoft.com/sql-server), Entity Framework Core 10                              |
| **Testing**    | MSTest v4 (`Microsoft.Testing.Platform`) + `WebApplicationFactory`, Vitest, Playwright E2E with failure artifact bundles |
| **Packaging**  | Docker, Docker Compose, Multi-Arch Container Images via GitHub Actions                                                   |

---

## Quick Start (Docker)

You can launch the full stack in seconds using Docker Compose:

```yaml
name: slide-prod

services:
  api:
    image: ghcr.io/tylersmart/slide:latest
    container_name: slide-api
    restart: unless-stopped
    ports:
      # Randomized host port (59035 -> 8080) to avoid port collisions across multiple apps on your NAS/server.
      - "59035:8080"
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_HTTP_PORTS: 8080
      ConnectionStrings__DefaultConnection: "Server=sqlserver;Database=Slide;User Id=sa;Password=YourStrongPassword123!_MustIncludeCaps;TrustServerCertificate=True;"
      Authentication__Jwt__Secret: "ReplaceWithAStrongSecretKeyAtLeast32CharactersLong!"
    depends_on:
      sqlserver:
        condition: service_healthy

  sqlserver:
    image: mcr.microsoft.com/mssql/server:2022-latest
    container_name: slide-sqlserver
    restart: unless-stopped
    environment:
      ACCEPT_EULA: "Y"
      MSSQL_SA_PASSWORD: "YourStrongPassword123!_MustIncludeCaps"
      MSSQL_PID: "Developer"
    volumes:
      - sqlserver_data:/var/opt/mssql
    healthcheck:
      test:
        [
          "CMD-SHELL",
          "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P 'YourStrongPassword123!_MustIncludeCaps' -C -Q 'SELECT 1' -b -o /dev/null",
        ]
      interval: 5s
      timeout: 5s
      retries: 24
      start_period: 20s

volumes:
  sqlserver_data:
```

Run `docker compose up -d` and open `http://localhost:59035` in your web browser.

---

## Documentation

- 🧩 **[Template Usage & Project Setup Guide](docs/template-usage.md)** — How to start a new project from this template while keeping `App.*` compatibility for future template syncs.
- 🔄 **[Upstream Template Sync Guide](docs/template-sync.md)** — How to merge upstream `FullStackTemplate` updates cleanly into downstream forks using `scripts/merge-template.ps1`.
- 🐳 **[Production Docker Deployment Guide](docs/deployment/docker-deployment.md)** — Step-by-step production deployment with reverse proxies, backups, and environment configuration.
- 🚀 **[TrueNAS Scale Deployment Guide](docs/deployment/truenas-scale.md)** — Native Docker Compose setup for TrueNAS Scale and ZFS datasets.
- 🔐 **[OIDC & SSO Authentication Guide](docs/deployment/oidc-authentication.md)** — Configure Single Sign-On with Google OAuth 2.0, Authentik, Keycloak, or Microsoft Entra ID.
- 🎭 **[Playwright E2E Testing & Debugging Guide](docs/e2e-testing-and-debugging.md)** — Running, visually debugging, and inspecting failure artifacts for Playwright tests.
- 🛠️ **[Contributing & Development Guide](docs/contributing.md)** — Workstation setup, EF Core migrations, code formatting, and test execution.
- 🏷️ **[Versioning & Release Guide](docs/releasing.md)** — Cutting versioned `v*.*.*` releases via Git tags or GitHub Releases to publish GHCR images.
- 🎨 **[Brand Assets & Monochrome Guidelines](docs/branding/README.md)** — VectorCraft master brand suite, monochrome SVG/PNG assets, and Material 3 adaptive tokens.

---

## License

This template is free and open-source software licensed under the **[MIT License](LICENSE)**.
