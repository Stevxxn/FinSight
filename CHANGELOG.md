
# Changelog

All notable changes to FinSight will be documented in this file.

The format is based on Keep a Changelog, and this project follows
Semantic Versioning.


## [0.2.0] - 2026-12-27

### Added

- Financial domain entities for accounts, categories,
  transactions, transfers, budgets, invoices, and invoice items.
- Money and MonthlyPeriod value objects.
- Domain exceptions and auditable base entities.
- Financial business rules and validation.
- PostgreSQL 18.7 development environment using Docker Compose.
- Entity Framework Core 10 persistence layer.
- Npgsql PostgreSQL provider.
- ASP.NET Core Identity persistence with UUID identifiers.
- Explicit entity configurations and relational mappings.
- Initial database migration.
- Incremental numeric integrity hardening migration.
- Database constraints and financial indexes.
- Testcontainers-based PostgreSQL integration testing.
- Database reset and test isolation mechanisms.
- 166 domain unit tests.
- 56 PostgreSQL integration tests.
- Data model, persistence, and testing documentation.

### Security

- Local database port restricted to loopback.
- Development credentials excluded from version control.
- API connection string managed through .NET User Secrets.
- User-scoped invoice duplicate detection.
- Six additional CHECK constraints rejecting NaN
  across fourteen numeric columns.
- NuGet dependency vulnerability audit.

### Quality

- 222 automated tests passing.
- 91.58% domain unit test line coverage.
- 89.44% domain unit test branch coverage.
- 98.39% infrastructure integration test line coverage.
- Successful Release configuration build.

### Known Limitations

- Authentication and authorization endpoints are not implemented.
- Complete user ownership enforcement remains pending.
- Financial concurrency controls require further validation.
- OCR and electronic invoice processing are not implemented.
- This release is intended for development and testing only.


## [0.1.0] - 2026-12-26

### Added

- Initial .NET 10 solution.
- Clean Architecture project structure.
- Domain, Application, Infrastructure, and API layers.
- Project dependency configuration.
- ASP.NET Core Web API.
- OpenAPI documentation.
- HTTPS development support.
- Native ASP.NET Core health check endpoint.
- Git ignore rules for multiple technologies.
- SDK version configuration.
- EditorConfig and Git attributes.
- Initial project documentation.

### Removed

- Default WeatherForecast demonstration endpoint.
