![FinSight Banner](assets/banner.svg)

# FinSight

> Track. Analyze. Understand.

![Status](https://img.shields.io/badge/status-development-0891b2)
![Version](https://img.shields.io/badge/version-0.3.0-blue)
![.NET](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18.7-4169E1)
![Docker](https://img.shields.io/badge/Docker-2496ED)
![Tests](https://img.shields.io/badge/tests-989%20passing-16a34a)
![Coverage](https://img.shields.io/badge/domain%20coverage-91.58%25-0891b2)
![License](https://img.shields.io/badge/license-MIT-green)

## Overview

FinSight is a personal finance management platform designed to help users track expenses, manage accounts, organize budgets, and digitize invoices through optical character recognition.

Part of **Project 2027**, a software engineering portfolio focused on modern technologies, scalable architectures, security and automated testing.

**Current milestone: v0.3.0 — Authentication & Authorization.** This development pre-release establishes the identity and security foundation for the financial API. It is not ready for production or real financial data.

## Implemented foundations

- Financial domain models, monetary precision, derived balances and internal transfers.
- PostgreSQL persistence, explicit EF Core mappings and incremental migrations.
- Email/password registration and login; Google Identity Services sign-in.
- JWT access tokens, persistent sessions, refresh rotation and replay detection.
- Individual and global session revocation, password changes and account lockout.
- User/Admin authorization, interactive administrator provisioning and administrative audit records.
- Rate limiting, secure cookies, CORS, CSRF protection, security headers and sanitized errors.
- Configurable security maintenance (disabled by default).
- Automated unit and PostgreSQL integration testing.

Financial CRUD endpoints, dashboards, React UI, OCR, Ecuadorian electronic invoice XML processing and CSV export are planned. Goals, recurring transactions and AI-assisted insights are future enhancements.

## Technology stack

| Component | Technology | Status |
|---|---|---|
| Backend | C#, ASP.NET Core, .NET 10 LTS | Implemented |
| Architecture | Clean Architecture | Implemented |
| Persistence | PostgreSQL 18.7, EF Core 10, Npgsql | Implemented |
| Identity | ASP.NET Core Identity, JWT, Google Identity Services | Implemented |
| Infrastructure | Docker Compose | Database implemented |
| Testing | xUnit, Testcontainers, Coverlet | Implemented |
| Frontend | React, TypeScript, Vite | Planned |
| UI and charts | Tailwind CSS, shadcn/ui, Recharts | Planned |
| OCR | Python, FastAPI, Tesseract | Planned |
| Frontend testing | Vitest, Playwright | Planned |
| CI/CD | GitHub Actions | Planned |

## Architecture

```mermaid
flowchart TD
    API[FinSight.Api] --> APP[FinSight.Application]
    API --> INF[FinSight.Infrastructure]
    APP --> DOM[FinSight.Domain]
    INF --> APP
    INF --> DOM
    INF --> DB[(PostgreSQL)]
    INF --> GOOGLE[Google identity validation]
    classDef api fill:#164e63,color:#ffffff,stroke:#0891b2
    classDef domain fill:#1e3a8a,color:#ffffff,stroke:#3b82f6
    classDef infra fill:#1e293b,color:#ffffff,stroke:#64748b
    class API api
    class DOM,APP domain
    class INF,DB,GOOGLE infra
```

| Layer | Responsibility |
|---|---|
| Domain | Financial entities, value objects and business rules |
| Application | Use cases, abstractions and contracts |
| Infrastructure | Persistence, identity and external integrations |
| API | HTTP endpoints, middleware and configuration |

The Domain layer is independent of EF Core and infrastructure frameworks.

## Project structure

```text
FinSight/
  .github/workflows/
  assets/
  docs/
    architecture/
    decisions/
    diagrams/
    security/
    testing/
  src/
    backend/
      FinSight.Api/
      FinSight.Application/
      FinSight.Domain/
      FinSight.Infrastructure/
    frontend/                  # Planned
    services/ocr/              # Planned
  tests/
    unit/
      FinSight.Domain.Tests/
      FinSight.Infrastructure.UnitTests/
    integration/
      FinSight.Infrastructure.Tests/
    e2e/                       # Planned
  .env.example
  compose.yaml
  dotnet-tools.json
  FinSight.slnx
  global.json
  CHANGELOG.md
  SECURITY.md
  LICENSE
```

## Financial domain

| Entity | Responsibility |
|---|---|
| Account | Cash, bank and savings accounts; opening balances |
| Category | Income and expense classification |
| Transaction | Individual financial movements |
| Transfer | Paired internal account movements |
| Budget | Monthly expense limits |
| Invoice | Invoice metadata and financial totals |
| InvoiceItem | Individual invoice line items |

Value objects: `Money` (USD, decimal precision) and `MonthlyPeriod` (monthly date boundaries). Negative balances are permitted; transaction and transfer amounts must be positive. The domain includes invoice duplicate detection and human review before invoice confirmation. PostgreSQL rejects NaN in financial numeric columns. Complete cross-user and aggregate enforcement remains a future financial API requirement.

## Authentication and security

| Control | Configuration |
|---|---|
| Passwords | 15–128 characters; provisional common-password blocklist |
| Password hashing | IdentityV3, PBKDF2-HMAC-SHA512, 210,000 iterations |
| Account lockout | 5 failed attempts, 15 minutes |
| Access token | HS256 JWT, 15 minutes, 30-second clock skew |
| Refresh token | 256-bit random token, SHA-256 hash at rest, 7-day lifetime |
| Session | Maximum 30 days; database-backed validation |
| Browser cookies | Secure, HttpOnly, SameSite Strict |
| Google challenge | Single-use, browser-bound, 5 minutes |
| Administration | Verified administrator, controlled CLI promotion |

Refresh rotation and reuse detection revoke compromised session families. Google identities are not automatically linked to local accounts by email. Password changes revoke sessions. Financial authorization must be implemented and tested separately.

## Database

PostgreSQL runs in Docker with a persistent volume, a digest-pinned image and a loopback-only development port. The current schema has 21 tables, including 7 financial tables, 7 Identity tables, 6 authentication/security tables and the migration history table.

| Migration | Purpose |
|---|---|
| InitialCreate | Initial schema |
| HardenNumericConstraints | Reject NaN |
| EnforceUniqueNormalizedEmail | Unique normalized email |
| AddAuthenticationSessionsAndRefreshTokens | Sessions and refresh tokens |
| AddGoogleAuthenticationChallenges | Browser-bound challenges |
| AddAdministrativeSecurity | Administrative locks and audit |
| AddAdministrativeSecurityEvents | Rejected administrative request events |

## Testing and quality

Final v0.3.0 Release regression: **989 passed, 0 failed, 0 skipped**, in 113.4 seconds.

| Suite | Tests | Line coverage | Branch coverage |
|---|---:|---:|---:|
| Domain Unit | 166 | 91.58% | 89.44% |
| Infrastructure Unit | 245 | 4.70% | 22.57% |
| Infrastructure Integration | 578 | 92.75% | 58.80% |

Integration tests use isolated PostgreSQL containers. Coverage reports have overlapping assemblies and different denominators; percentages must not be averaged. Infrastructure unit coverage includes persistence and generated migration code primarily exercised by integration tests. Coverage is not proof of security.

## Getting started

Prerequisites: .NET SDK 10.0.405 or compatible patch, Git, Docker with Compose, PowerShell and a Google OAuth web client ID for local startup.

### 1. Clone and restore

```powershell
git clone https://github.com/Stevxxn/FinSight.git
cd FinSight
dotnet restore FinSight.slnx
dotnet tool restore
```

### 2. Configure PostgreSQL

```powershell
if (-not (Test-Path .env)) {
    Copy-Item .env.example .env
}
```

Edit `.env` locally. Use a strong unique hexadecimal password (for example, 32 random bytes encoded as hex). Never commit `.env`. The following setup assumes the default database name, username and port.

```dotenv
POSTGRES_DB=finsight
POSTGRES_USER=finsight_dev
POSTGRES_PASSWORD=
POSTGRES_PORT=5432
```

```powershell
docker compose up -d --wait
docker compose ps
```

### 3. Configure development secrets

```powershell
$apiProject = 'src/backend/FinSight.Api/FinSight.Api.csproj'
$dbPassword = [regex]::Match((Get-Content .env -Raw), '(?m)^POSTGRES_PASSWORD=([^\r\n]+)').Groups[1].Value
if ($dbPassword -notmatch '^[0-9a-fA-F]{64}$') {
    throw 'Configure a 64-character hexadecimal development password for this example.'
}
@{
    'ConnectionStrings:DefaultConnection' = "Host=127.0.0.1;Port=5432;Database=finsight;Username=finsight_dev;Password=$dbPassword"
} | ConvertTo-Json | dotnet user-secrets set --project $apiProject
Remove-Variable dbPassword
```

Generate a JWT key only for a new local installation. Replacing an existing key invalidates previously signed access tokens.

```powershell
$keyBytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $rng.GetBytes($keyBytes)
    @{ 'Jwt:SigningKeyBase64' = [Convert]::ToBase64String($keyBytes) } |
        ConvertTo-Json | dotnet user-secrets set --project $apiProject
} finally {
    $rng.Dispose()
    [Array]::Clear($keyBytes, 0, $keyBytes.Length)
    Remove-Variable keyBytes, rng
}
```

Create a Web application OAuth client in Google Cloud, configure the consent screen and authorized JavaScript origin `https://localhost:7082`, and add test users if required. The ID-token flow does not require a Google client secret. Configure the client ID:

```powershell
$googleClientId = Read-Host 'Google OAuth web client ID'
@{ 'Google:ClientId' = $googleClientId } | ConvertTo-Json |
    dotnet user-secrets set --project $apiProject
Remove-Variable googleClientId
```

User Secrets are development-only storage, not a production secret vault. Do not print or share their contents.

### 4. Apply migrations and run

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet ef database update --project src/backend/FinSight.Infrastructure --startup-project src/backend/FinSight.Api --context FinSightDbContext
dotnet build FinSight.slnx
dotnet dev-certs https --trust
dotnet run --project src/backend/FinSight.Api --launch-profile https
```

Default API URL: `https://localhost:7082`. Startup initializes roles, not administrators; migrations are applied explicitly.

## API endpoints

| Method | Endpoint | Access |
|---|---|---|
| GET | /health | Public; liveness only |
| GET | /openapi/v1.json | Development only |
| POST | /api/auth/register | Public |
| POST | /api/auth/login | Public |
| POST | /api/auth/google/challenge | Public |
| POST | /api/auth/google | Public |
| POST | /api/auth/refresh | Refresh cookie |
| GET | /api/auth/me | Bearer |
| GET | /api/auth/sessions | Bearer |
| DELETE | /api/auth/sessions/{id} | Bearer |
| POST | /api/auth/logout | Bearer |
| POST | /api/auth/logout-all | Bearer |
| POST | /api/auth/change-password | Bearer |
| GET | /api/admin/users | Verified Admin |
| GET | /api/admin/users/{id} | Verified Admin |
| POST | /api/admin/users/{id}/lock | Verified Admin |
| POST | /api/admin/users/{id}/unlock | Verified Admin |
| POST | /api/admin/users/{id}/revoke-sessions | Verified Admin |

Authentication mutations require `X-FinSight-Request: browser`, except refresh which requires `X-FinSight-Request: refresh`. Use `Authorization: Bearer <access-token>` for protected endpoints. Browser requests must comply with the HTTPS origin allowlist and use credentials for cookie flows. Keep access tokens in memory rather than localStorage. No production browser frontend is included yet.

Administrator provisioning (after schema and roles are initialized) is interactive and requires an existing verified account:

```powershell
dotnet run --project src/backend/FinSight.Api -- admin promote
```

There is no public administrator registration or email verification workflow yet.

## Running tests

Docker must be running for integration tests.

```powershell
dotnet test FinSight.slnx -c Release
dotnet test tests/unit/FinSight.Domain.Tests
dotnet test tests/unit/FinSight.Infrastructure.UnitTests
dotnet test tests/integration/FinSight.Infrastructure.Tests
dotnet test FinSight.slnx -c Release --collect "XPlat Code Coverage"
```

## Documentation

- [Architecture overview](docs/architecture/overview.md)
- [Data model](docs/architecture/data-model.md)
- [Persistence architecture](docs/architecture/persistence.md)
- [Authentication architecture](docs/architecture/authentication.md)
- [Threat model](docs/security/threat-model.md)
- [Security audit v0.3.0](docs/security/security-audit-v0.3.0.md)
- [Domain testing](docs/testing/domain-testing.md)
- [Integration testing](docs/testing/integration-testing.md)
- [Authentication coverage baseline](docs/testing/authentication-coverage.md)
- [Security hardening tests](docs/testing/security-hardening-testing.md)
- [Changelog](CHANGELOG.md) and [Security policy](SECURITY.md)

## Roadmap

| Version | Milestone | Status |
|---|---|---|
| v0.1.0 | Project Foundation | Completed |
| v0.2.0 | Domain & Persistence | Completed |
| v0.3.0 | Authentication & Authorization | Completed |
| v0.4.0 | Accounts, Categories & Transactions | Next |
| v0.5.0 | Budgets & Analytics | Planned |
| v0.6.0 | React Frontend | Planned |
| v0.7.0 | OCR & Electronic Invoices | Planned |
| v0.8.0 | Containerized Architecture | Planned |
| v0.9.0 | Testing, Security & CI/CD | Planned |
| v1.0.0 | First Stable Release | Planned |

## Security limitations

Development only. Mandatory email verification, password recovery, MFA, comprehensive compromised-password screening, production host and secret configuration, distributed rate limiting, browser end-to-end tests and load testing remain pending. Financial resource ownership and aggregate concurrency require further validation. Security maintenance is disabled by default. The internal audit is not independent certification. Use synthetic data only. See [SECURITY.md](SECURITY.md).

## Author

Developed by [Stevxxn](https://github.com/Stevxxn).

**Project 2027 | Project 01/12**

## License

Distributed under the [MIT License](LICENSE).
