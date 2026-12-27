
# Persistence Architecture

## Overview

FinSight uses PostgreSQL as its relational database
and Entity Framework Core as its object-relational mapper.

Persistence concerns are implemented in the Infrastructure
layer, keeping the Domain layer independent of database
providers and frameworks.

## Architecture

```mermaid
flowchart TD
    API[FinSight.Api] --> INF[FinSight.Infrastructure]
    API --> APP[FinSight.Application]
    INF --> APP
    INF --> DOM[FinSight.Domain]
    APP --> DOM
    INF --> EF[Entity Framework Core]
    EF --> NP[Npgsql]
    NP --> PG[(PostgreSQL)]
```

## Database Configuration

| Property | Value |
|---|---|
| Database Engine | PostgreSQL 18.7 |
| Database Name | finsight |
| Development Port | 5432 |
| Time Zone | UTC |
| Default Currency | USD |
| Identifier Type | UUID |
| Monetary Precision | numeric(18,2) |
| Quantity and Unit Price | numeric(18,6) |

PostgreSQL runs inside Docker with a persistent volume.

The development database port is bound to the local
loopback interface.

## Entity Framework Core

The FinSightDbContext manages financial entities and
ASP.NET Core Identity persistence.

Entity mappings are implemented using separate
IEntityTypeConfiguration classes.

This approach separates persistence configuration
from financial domain entities.

## Database Schema

### Financial Tables

| Table | Responsibility |
|---|---|
| accounts | Financial accounts |
| categories | Income and expense categories |
| transactions | Financial movements |
| transfers | Internal account transfers |
| budgets | Monthly expense budgets |
| invoices | Invoice metadata and totals |
| invoice_items | Individual invoice line items |

### Identity Tables

- users
- roles
- user_roles
- user_claims
- role_claims
- user_logins
- user_tokens

The EF Core migration history table tracks applied
schema migrations.

Identity persistence is available, but authentication
and authorization endpoints are not yet implemented.

## Schema Statistics

| Metric | Count |
|---|---:|
| Tables, including migration history | 15 |
| Primary keys | 15 |
| Foreign keys | 17 |
| CHECK constraints | 34 |
| NOT NULL constraints | 78 |
| Physical indexes | 36 |

## Financial Design Decisions

- Monetary calculations use decimal values.
- Account balances are derived from financial movements.
- Negative account balances are permitted.
- Transfers generate incoming and outgoing movements.
- Transfers are excluded from income and expense totals.
- Monthly budgets are unique per category and period.
- Invoice file hashes are unique per user.
- Electronic invoice access keys are unique per user.
- Invoice items belong to an invoice aggregate.
- Special NaN numeric values are rejected by PostgreSQL.

## Migrations

Database schema changes are managed through
incremental EF Core migrations.

| Migration | Description |
|---|---|
| InitialCreate | Initial relational schema |
| HardenNumericConstraints | Additional numeric constraints |

Applied migrations should not be rewritten.

New migrations should be reviewed and tested before
being applied to the development database.

## Configuration and Secrets

Development database credentials are stored in a local
environment file excluded from version control.

The API connection string is stored using .NET User Secrets.

Production deployments must use an appropriate secret
management mechanism.

User Secrets and local environment files are development
conveniences, not encrypted production secret stores.

## Security Boundaries

Domain validation and database constraints provide
complementary integrity controls.

The current database schema does not enforce every
cross-user ownership relationship or aggregate invariant.

Application services must enforce user ownership,
authorization, transactional consistency, and appropriate
concurrency controls before real financial data is accepted.

The database is currently intended for local development
and automated testing only.
