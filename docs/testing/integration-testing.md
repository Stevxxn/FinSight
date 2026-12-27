
# Integration Testing

## Overview

FinSight uses automated integration tests to validate
its persistence layer against a real PostgreSQL database.

The integration test suite complements domain unit tests
by verifying database mappings, migrations, constraints,
relationships, transactional behavior, and data isolation.

## Technology Stack

| Technology | Version |
|---|---|
| .NET | 10 LTS |
| PostgreSQL | 18.7 |
| Entity Framework Core | 10.0.16 |
| Npgsql EF Core Provider | 10.0.4 |
| Testcontainers for .NET | 4.17.0 |
| xUnit | 2.9.3 |
| Coverlet Collector | 6.0.4 |

## Test Architecture

The integration tests use a dedicated PostgreSQL container
managed by Testcontainers.

```mermaid
flowchart TD
    A[xUnit Integration Tests] --> B[PostgreSQL Fixture]
    B --> C[Testcontainers]
    C --> D[Temporary PostgreSQL Database]
    B --> E[FinSightDbContext]
    E --> D
    B --> F[EF Core Migrations]
    F --> D
```

### Database Isolation

- Dedicated database named `finsight_test`.
- Randomly generated database password.
- Dynamically assigned host port.
- PostgreSQL image pinned by SHA-256 digest.
- Automatic container lifecycle management.
- Sequential execution within the PostgreSQL collection.
- Database reset before each persistence test.
- Database name verification before truncation.
- Migration history preserved during database resets.

The integration tests do not use the development database.

## Test Distribution

| Test Suite | Tests | Passed |
|---|---:|---:|
| Database Migrations | 5 | 5 |
| Identity Persistence | 3 | 3 |
| Account Persistence | 5 | 5 |
| Category Persistence | 4 | 4 |
| Transaction Persistence | 6 | 6 |
| Transfer Persistence | 6 | 6 |
| Budget Persistence | 4 | 4 |
| Invoice Persistence | 8 | 8 |
| Numeric Constraints | 14 | 14 |
| Database Isolation | 1 | 1 |
| **Total** | **56** | **56** |

## Validated Persistence Rules

### Accounts and Categories

- Entity persistence and retrieval.
- Negative account opening balances.
- Entity updates.
- User foreign key enforcement.
- Supported currency validation.
- Category type validation.

### Transactions and Transfers

- Income and expense persistence.
- Derived account balances.
- Positive transaction amounts.
- Required financial relationships.
- Transfer movement persistence.
- Combined balance preservation.
- Transfer exclusion from income and expense totals.
- Duplicate transfer movement prevention.
- Explicit database transaction rollback.

### Budgets

- Monthly budget persistence.
- Budget amount updates.
- Duplicate monthly budget prevention.
- Independent monthly budget periods.

### Invoices

- Pending invoice persistence.
- Invoice metadata and item persistence.
- Monetary total preservation.
- Duplicate file hash detection.
- Duplicate electronic access key detection.
- User-scoped duplicate detection.
- Confirmed invoice and expense relationships.
- Cascading invoice item deletion.

## Numeric Integrity Hardening

PostgreSQL supports the special numeric value `NaN`,
which cannot be represented by the C# decimal type.

Standard positive and nonnegative numeric comparisons
do not necessarily reject this value.

FinSight introduces six additional CHECK constraints
to reject NaN across fourteen numeric columns.

| Table | Protected Columns |
|---|---|
| accounts | opening_balance |
| transactions | amount |
| transfers | amount |
| budgets | amount |
| invoices | subtotal, discount_total, tax_total, total |
| invoice_items | quantity, unit_price, discount, tax_amount, subtotal, total |

Fourteen parameterized regression tests verify that
PostgreSQL rejects these invalid values.

## Database Migrations

| Migration | Purpose |
|---|---|
| InitialCreate | Initial database schema |
| HardenNumericConstraints | Numeric integrity hardening |

The test database automatically applies all migrations
during fixture initialization.

## Final Validation Results

Release: v0.2.0

Configuration: Release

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

Coverage reports are generated independently and
must not be added together.

Infrastructure branch coverage is reported as zero
by the current coverage collector and requires
further interpretation.

Coverage does not establish complete functional
correctness or security.

## Running the Tests

Docker must be running before executing integration tests.

From the repository root:

```powershell
dotnet restore
dotnet build FinSight.slnx
dotnet test FinSight.slnx --no-build
```

Run integration tests only:

```powershell
dotnet test tests/integration/FinSight.Infrastructure.Tests
```

Generate coverage reports:

```powershell
dotnet test FinSight.slnx `
    --configuration Release `
    --collect:"XPlat Code Coverage" `
    --results-directory TestResults/coverage
```

## Infrastructure Reliability

A transient Testcontainers resource reaper
initialization failure occurred during development.

Subsequent executions completed successfully without
changing dependencies or disabling automatic cleanup.

The root cause was not conclusively identified.

## Current Limitations

The current test suite does not establish:

- Complete authentication and authorization.
- Database-level enforcement of every ownership relationship.
- Protection against all concurrent financial operations.
- Database-level enforcement of every aggregate invariant.
- Full migration downgrade and upgrade compatibility.
- Ecuadorian electronic invoice regulatory compliance.
- OCR accuracy and document processing reliability.
- API endpoint and frontend behavior.
- Production readiness.

These areas will be addressed in subsequent releases.

Only synthetic financial data should be used at this stage.
