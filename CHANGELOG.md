# Changelog

All notable changes to FinSight will be documented in this file.

The format is based on Keep a Changelog, and this project follows Semantic Versioning.

## [Unreleased]

## [0.3.0] - 2026-12-30

### Added

- ASP.NET Core Identity authentication, email/password registration and login, custom password validation and automatic account lockout.
- Unique normalized email enforcement.
- JWT Bearer authentication with HS256 signing and persistent authentication sessions.
- Cryptographically secure refresh token generation, atomic rotation and reuse detection.
- Individual and global session revocation and secure password changes.
- Google Identity Services authentication with single-use browser-bound challenges.
- User and Admin authorization policies and interactive administrator provisioning CLI.
- Administrative user listing, search, pagination, temporary and indefinite locks, and session revocation.
- Transactional administrative audit records and independent rejected administrative request auditing.
- Configurable background maintenance for expired authentication data and security events.
- Five additional PostgreSQL migrations.
- Authentication architecture, threat model, testing documentation and internal security audit.

### Security

- SHA-256 refresh token hash persistence and database-backed JWT session validation.
- Secure, HttpOnly, SameSite Strict cookies and refresh request validation header.
- Prevention of automatic email-based external account linking.
- Verified administrator requirements, protection against public privilege assignment and protected administrator accounts.
- User-level and session-level concurrency controls; revocation after administrative locking or password changes.
- Restricted administrative response contracts.
- Global, pre-authentication and endpoint-specific rate limiting.
- Explicit CORS allowlists, CSRF controls, security headers, request size restrictions and sanitized exceptions.
- Transactional cleanup of expired sessions and refresh tokens.
- Explicit IdentityV3 password hashing with 210,000 PBKDF2 iterations.

### Quality

- 989 automated tests passing: 166 domain unit, 245 infrastructure unit and 578 integration tests.
- Final Release regression: zero failures or skips; 113.4 seconds.
- Domain unit coverage: 91.58% lines, 89.44% branches.
- Infrastructure unit coverage: 4.70% lines, 22.57% branches.
- Infrastructure integration coverage: 92.75% lines, 58.80% branches.
- Maintenance concurrency, rollback and simulated-time worker tests.
- CORS exception response and password hashing compatibility tests.
- Seven applied migrations and 21 database tables.
- Real Google Sign-In development smoke test and manual session management API validation.
- Internal dependency and repository security review.

### Known Limitations

- Development pre-release; not ready for production deployment.
- Mandatory email verification, password recovery and MFA remain pending.
- Rate limiting remains instance-local; full browser end-to-end and load testing are pending.
- Automatic security maintenance is disabled by default.
- Production host restrictions, secret management and centralized monitoring remain pending.
- Financial API resource ownership enforcement and aggregate concurrency validation remain pending.
- xUnit v3 migration is deferred to a later quality milestone.

## [0.2.0] - 2026-12-27

### Added

- Financial domain entities for accounts, categories, transactions, transfers, budgets, invoices, and invoice items.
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
- Six additional CHECK constraints rejecting NaN across fourteen numeric columns.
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
