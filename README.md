
![FinSight Banner](assets/banner.svg)

# FinSight

> Track. Analyze. Understand.

![Status](https://img.shields.io/badge/status-in%20development-0891b2)
![Version](https://img.shields.io/badge/version-0.2.0-blue)
![.NET](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18.7-4169E1)
![Docker](https://img.shields.io/badge/Docker-2496ED)
![Tests](https://img.shields.io/badge/tests-222%20passing-16a34a)
![Coverage](https://img.shields.io/badge/domain%20coverage-91.58%25-0891b2)
![License](https://img.shields.io/badge/license-MIT-green)

## Overview

FinSight is a personal finance management platform designed
to help users track expenses, manage accounts, organize
budgets, and digitize invoices through optical character
recognition.

The project is part of **Project 2027**, a software engineering
portfolio focused on modern technologies, scalable
architectures, security, automated testing, and professional
development practices.

FinSight is currently in active development.

The latest development milestone, **v0.2.0 — Domain &
Persistence**, establishes the financial domain model,
relational database, and automated testing infrastructure.

## Features

### Implemented Foundations

- Financial domain entities and business rules.
- Cash, bank, and savings account models.
- Income and expense transaction models.
- Internal account transfers.
- Custom and predefined category models.
- Monthly budget models.
- Invoice and invoice item models.
- Monetary precision validation.
- Derived account balances.
- User-scoped invoice duplicate detection.
- PostgreSQL persistence.
- Incremental database migrations.
- ASP.NET Core Identity persistence.
- Automated unit and integration testing.

### Planned Functionality

- User registration and authentication.
- JWT-based authorization.
- Financial management REST API.
- Interactive financial dashboards.
- Responsive React frontend.
- Invoice digitization using OCR.
- Ecuadorian electronic invoice XML processing.
- CSV data export.
- Financial goals and recurring transactions.
- AI-assisted financial insights.

## Technology Stack

| Component | Technology | Status |
|---|---|---|
| Backend | C#, ASP.NET Core, .NET 10 LTS | Implemented |
| Architecture | Clean Architecture | Implemented |
| Database | PostgreSQL 18.7 | Implemented |
| ORM | Entity Framework Core 10 | Implemented |
| Database Provider | Npgsql | Implemented |
| Identity | ASP.NET Core Identity | Persistence only |
| Infrastructure | Docker, Docker Compose | Database implemented |
| Unit Testing | xUnit | Implemented |
| Integration Testing | Testcontainers | Implemented |
| Code Coverage | Coverlet | Implemented |
| Frontend | React, TypeScript, Vite | Planned |
| UI | Tailwind CSS, shadcn/ui | Planned |
| Visualization | Recharts | Planned |
| OCR Service | Python, FastAPI, Tesseract | Planned |
| Frontend Testing | Vitest, Playwright | Planned |
| CI/CD | GitHub Actions | Planned |

## Architecture

FinSight follows Clean Architecture principles,
separating financial business rules from infrastructure
and presentation concerns.

```mermaid
flowchart TD
    API[FinSight.Api]
    APP[FinSight.Application]
    DOM[FinSight.Domain]
    INF[FinSight.Infrastructure]
    DB[(PostgreSQL)]

    API --> APP
    API --> INF
    APP --> DOM
    INF --> APP
    INF --> DOM
    INF --> DB

    classDef api fill:#164e63,color:#ffffff,stroke:#0891b2
    classDef domain fill:#1e3a8a,color:#ffffff,stroke:#3b82f6
    classDef infra fill:#1e293b,color:#ffffff,stroke:#64748b

    class API api
    class DOM,APP domain
    class INF,DB infra
```

| Layer | Responsibility |
|---|---|
| Domain | Financial entities, value objects, and business rules |
| Application | Use cases, abstractions, and orchestration |
| Infrastructure | Database persistence and external integrations |
| API | HTTP endpoints and application configuration |

The Domain layer remains independent of Entity Framework
Core, PostgreSQL, and external infrastructure frameworks.

## Project Structure

```text
FinSight/
├── .github/
│   └── workflows/
├── assets/
├── docs/
│   ├── architecture/
│   ├── decisions/
│   ├── diagrams/
│   └── testing/
├── src/
│   ├── backend/
│   │   ├── FinSight.Api/
│   │   ├── FinSight.Application/
│   │   ├── FinSight.Domain/
│   │   └── FinSight.Infrastructure/
│   ├── frontend/              # Planned
│   └── services/
│       └── ocr/               # Planned
├── tests/
│   ├── unit/
│   │   └── FinSight.Domain.Tests/
│   ├── integration/
│   │   └── FinSight.Infrastructure.Tests/
│   └── e2e/                   # Planned
├── .env.example
├── compose.yaml
├── dotnet-tools.json
├── FinSight.slnx
├── global.json
├── CHANGELOG.md
├── SECURITY.md
└── LICENSE
```

## Financial Domain

The current domain model includes seven financial entities,
supported by ASP.NET Core Identity user persistence.

| Entity | Responsibility |
|---|---|
| Account | Financial accounts and opening balances |
| Category | Income and expense classification |
| Transaction | Individual financial movements |
| Transfer | Internal account transfers |
| Budget | Monthly expense limits |
| Invoice | Invoice metadata and financial totals |
| InvoiceItem | Individual invoice line items |

### Value Objects

- `Money`: monetary precision, currency, and arithmetic.
- `MonthlyPeriod`: monthly financial periods and date boundaries.

### Financial Integrity

- Decimal-based monetary calculations.
- USD currency support.
- Negative account balances permitted.
- Positive transaction and transfer amounts.
- Derived account balances.
- Paired incoming and outgoing transfer movements.
- Monthly budget uniqueness.
- Invoice duplicate detection.
- Human review required by the invoice confirmation workflow.
- PostgreSQL rejection of special NaN numeric values.

## Database

FinSight uses PostgreSQL running in Docker with a persistent
volume and a development port restricted to the local
loopback interface.

### Schema Statistics

| Metric | Count |
|---|---:|
| Financial tables | 7 |
| Identity tables | 7 |
| Migration history tables | 1 |
| Total tables | 15 |
| Primary keys | 15 |
| Foreign keys | 17 |
| CHECK constraints | 34 |
| NOT NULL constraints | 78 |
| Physical indexes | 36 |

### Migrations

| Migration | Purpose |
|---|---|
| InitialCreate | Initial relational database schema |
| HardenNumericConstraints | Reject NaN across fourteen numeric columns |

Database mappings are implemented using explicit
`IEntityTypeConfiguration` classes.

## Testing and Quality

FinSight combines domain unit testing with integration
testing against a real PostgreSQL database.

Integration tests use temporary Docker containers managed
by Testcontainers, independently of the development database.

### Latest Validation — v0.2.0

| Metric | Result |
|---|---:|
| Unit tests | 166 |
| Integration tests | 56 |
| Total tests | 222 |
| Passed | 222 |
| Failed | 0 |
| Skipped | 0 |
| Success rate | 100% |

### Code Coverage

| Assembly / Test Suite | Line Coverage | Branch Coverage |
|---|---:|---:|
| Domain / Unit | 91.58% | 89.44% |
| Domain / Integration | 68.93% | 50.75% |
| Infrastructure / Integration | 98.39% | 0.00% |

Coverage results are from independent Release configuration
reports and must not be added together.

Infrastructure branch coverage requires further interpretation.
These metrics do not establish complete correctness or security.

### Integration Test Distribution

| Test Suite | Tests |
|---|---:|
| Database migrations | 5 |
| Identity persistence | 3 |
| Account persistence | 5 |
| Category persistence | 4 |
| Transaction persistence | 6 |
| Transfer persistence | 6 |
| Budget persistence | 4 |
| Invoice persistence | 8 |
| Numeric constraints | 14 |
| Database isolation | 1 |
| **Total** | **56** |

## Getting Started

### Prerequisites

- .NET 10 SDK, version 10.0.405 or compatible patch.
- Git.
- Docker with Docker Compose.
- PowerShell for the following setup commands.

### 1. Clone the Repository

```powershell
git clone https://github.com/Stevxxn/FinSight.git
cd FinSight
```

### 2. Restore Dependencies

```powershell
dotnet restore FinSight.slnx
dotnet tool restore
```

### 3. Configure PostgreSQL

Create the local environment file:

```powershell
Copy-Item .env.example .env
```

Edit `.env` and provide a strong, unique database password.

```dotenv
POSTGRES_DB=finsight
POSTGRES_USER=finsight_dev
POSTGRES_PASSWORD=
POSTGRES_PORT=5432
```

The password must not be empty.

Never commit the actual `.env` file.

### 4. Start PostgreSQL

```powershell
docker compose up -d --wait
docker compose ps
```

### 5. Configure the API Connection String

FinSight uses .NET User Secrets for local development.

Read the database password from the local environment file:

```powershell
$envContent = Get-Content .env -Raw

$dbPassword = [regex]::Match(
    $envContent,
    '(?m)^POSTGRES_PASSWORD=([^\r\n]+)'
).Groups[1].Value

if ([string]::IsNullOrWhiteSpace($dbPassword)) {
    throw "POSTGRES_PASSWORD must be configured."
}

$connectionString = "Host=127.0.0.1;Port=5432;Database=finsight;Username=finsight_dev;Password=$dbPassword"

@{
    "ConnectionStrings:DefaultConnection" = $connectionString
} | ConvertTo-Json | dotnet user-secrets set `
    --project src/backend/FinSight.Api/FinSight.Api.csproj

Remove-Variable envContent, dbPassword, connectionString
```

These commands assume the default database name, username,
and port from `.env.example`.

Use a password containing only hexadecimal characters
or another connection-string-safe format for this example.

### 6. Apply Database Migrations

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"

dotnet ef database update `
    --project src/backend/FinSight.Infrastructure `
    --startup-project src/backend/FinSight.Api `
    --context FinSightDbContext
```

### 7. Build the Solution

```powershell
dotnet build FinSight.slnx
```

### 8. Run the API

Trust the local development certificate:

```powershell
dotnet dev-certs https --trust
```

Start the application:

```powershell
dotnet run --project src/backend/FinSight.Api `
    --launch-profile https
```

### Available Endpoints

| Method | Endpoint | Description |
|---|---|---|
| GET | /health | Application liveness status |
| GET | /openapi/v1.json | OpenAPI document in development |

Default development URL: https://localhost:7082

The current health endpoint does not verify database readiness.

## Running Tests

Docker must be running for integration tests.

### All Tests

```powershell
dotnet test FinSight.slnx
```

### Unit Tests

```powershell
dotnet test tests/unit/FinSight.Domain.Tests
```

### Integration Tests

```powershell
dotnet test tests/integration/FinSight.Infrastructure.Tests
```

### Release Build

```powershell
dotnet build FinSight.slnx --configuration Release
```

### Code Coverage

```powershell
dotnet test FinSight.slnx `
    --configuration Release `
    --collect:"XPlat Code Coverage" `
    --results-directory TestResults/coverage
```

## Documentation

| Document | Description |
|---|---|
| [Architecture Overview](docs/architecture/overview.md) | System architecture and dependencies |
| [Data Model](docs/architecture/data-model.md) | Financial entities and business rules |
| [Persistence Architecture](docs/architecture/persistence.md) | Database mappings and design decisions |
| [Domain Testing](docs/testing/domain-testing.md) | Initial unit testing baseline |
| [Integration Testing](docs/testing/integration-testing.md) | PostgreSQL testing and final validation |
| [Changelog](CHANGELOG.md) | Version history |
| [Security Policy](SECURITY.md) | Security guidelines |

## Roadmap

| Version | Milestone | Status |
|---|---|---|
| v0.1.0 | Project Foundation | Completed |
| v0.2.0 | Domain & Persistence | Completed |
| v0.3.0 | Authentication & Authorization | Next |
| v0.4.0 | Financial Management API | Planned |
| v0.5.0 | Budgets & Analytics | Planned |
| v0.6.0 | React Frontend | Planned |
| v0.7.0 | OCR & Electronic Invoices | Planned |
| v0.8.0 | Containerized Architecture | Planned |
| v0.9.0 | Testing, Security & CI/CD | Planned |
| v1.0.0 | First Stable Release | Planned |

## Security

Current security and integrity measures include:

- Development credentials excluded from version control.
- API connection string managed through .NET User Secrets.
- Local database port restricted to loopback.
- PostgreSQL image pinned by SHA-256 digest.
- Financial domain validation.
- Database-level integrity constraints.
- User-scoped invoice duplicate detection.
- Isolated integration test databases.
- NuGet dependency vulnerability auditing.

### Current Limitations

FinSight is not ready for production use.

Authentication endpoints, complete ownership enforcement,
concurrency controls, OCR processing, and comprehensive
security validation remain pending.

The current database schema does not enforce every
cross-user relationship or financial aggregate invariant.

Only synthetic financial information should be used
during development and testing.

See [SECURITY.md](SECURITY.md) for additional information.

## Author

Developed by [Stevxxn](https://github.com/Stevxxn).

**Project 2027 | Project 01/12**

## License

Distributed under the [MIT License](LICENSE).
