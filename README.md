![FinSight Banner](assets/banner.svg)
# FinSight

> Track. Analyze. Understand.

![Status](https://img.shields.io/badge/status-in%20development-0891b2)
![Version](https://img.shields.io/badge/version-0.1.0-blue)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![License](https://img.shields.io/badge/license-MIT-green)

## Overview

FinSight is an intelligent personal finance management platform
designed to help users track expenses, manage accounts, organize
budgets, and digitize invoices through optical character recognition.

The project is being developed as part of Project 2027, a software
engineering portfolio focused on modern technologies, scalable
architectures, security, and professional development practices.

## Planned Features

- Personal account management.
- Income and expense tracking.
- Transfers between personal accounts.
- Custom financial categories.
- Monthly budget management.
- Interactive financial dashboards.
- Invoice digitization using OCR.
- Ecuadorian electronic invoice XML processing.
- CSV data export.
- Secure authentication and authorization.

## Technology Stack

| Component | Technology |
|---|---|
| Backend | C#, ASP.NET Core, .NET 10 |
| Frontend | React, TypeScript, Vite |
| UI | Tailwind CSS, shadcn/ui |
| Database | PostgreSQL |
| ORM | Entity Framework Core |
| OCR Service | Python, FastAPI, Tesseract |
| Infrastructure | Docker, Docker Compose |
| Testing | xUnit, Vitest, Playwright |
| CI/CD | GitHub Actions |

## Architecture

FinSight follows Clean Architecture principles, separating business
logic from infrastructure and presentation concerns.

- Domain: entities and business rules.
- Application: use cases and abstractions.
- Infrastructure: persistence and external integrations.
- API: HTTP endpoints and application configuration.

## Current Implementation

- .NET 10 solution with four architectural layers.
- Configured project dependencies.
- ASP.NET Core Web API.
- HTTPS development configuration.
- OpenAPI documentation.
- Health check endpoint.
- Git and code formatting configuration.

## Getting Started

### Prerequisites

- .NET 10 SDK, version 10.0.405 or compatible patch.
- Git.

### Build

```bash
dotnet restore FinSight.slnx
dotnet build FinSight.slnx
```

### Run the API

Trust the local development certificate:

```bash
dotnet dev-certs https --trust
```

Start the application:

```bash
dotnet run --project src/backend/FinSight.Api --launch-profile https
```

### Available Endpoints

| Method | Endpoint | Description |
|---|---|---|
| GET | /health | Application health status |
| GET | /openapi/v1.json | OpenAPI documentation in development |

Default development URL: https://localhost:7082

## Roadmap

- [x] Development environment.
- [x] Backend architecture.
- [x] HTTPS and health checks.
- [ ] Domain entities and database.
- [ ] Authentication and authorization.
- [ ] Financial management modules.
- [ ] React frontend.
- [ ] OCR microservice.
- [ ] Docker integration.
- [ ] Automated testing and CI/CD.
- [ ] Production-ready release.

## Security

Please refer to SECURITY.md for security guidelines.

FinSight is currently under active development and should not be
used to store real financial information.

## Author

Developed by [Stevxxn](https://github.com/Stevxxn).

Part of Project 2027 — Project 01/12.

## License

Distributed under the MIT License.
