
# FinSight Architecture

## Architectural Style

FinSight uses Clean Architecture to separate business rules,
application workflows, infrastructure, and HTTP presentation.

## Backend Layers

### Domain

Contains business entities, value objects, and domain rules.
This layer must remain independent of external frameworks.

### Application

Contains application use cases, interfaces, and data contracts.
Depends on the Domain layer.

### Infrastructure

Implements persistence and external service integrations.
Depends on Application and Domain.

### API

Exposes HTTP endpoints and configures dependency injection.
Depends on Application and Infrastructure.

## Project Dependencies

```mermaid
graph TD
    API[FinSight.Api] --> APP[FinSight.Application]
    API --> INF[FinSight.Infrastructure]
    INF --> APP
    INF --> DOM[FinSight.Domain]
    APP --> DOM
```

## Planned System Components

```mermaid
graph TD
    UI[React Frontend] --> API[ASP.NET Core API]
    API --> DB[(PostgreSQL)]
    API --> OCR[Python OCR Service]
    OCR --> TESS[Tesseract OCR]
```

## Design Principles

- Separation of concerns.
- Dependency inversion.
- Testability.
- Secure defaults.
- Explicit business rules.
- Reproducible development environments.

## Implementation Status

The backend solution and project references have been created.

Database persistence, domain entities, authentication, frontend,
OCR, and container orchestration are planned for future releases.
