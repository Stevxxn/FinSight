
# Changelog

All notable changes to FinSight will be documented in this file.

The format is based on Keep a Changelog, and this project follows
Semantic Versioning.


## [Unreleased]

### Added

- Added secure password change functionality.
- Added configurable background security maintenance.
- Added automatic cleanup of expired authentication data.

- ASP.NET Core Identity authentication and user management.
- Email and password registration and login.
- Custom password validation and automatic account lockout.
- Unique normalized email enforcement.
- JWT Bearer authentication with HS256 signing.
- Persistent authentication sessions.
- Cryptographically secure refresh token generation.
- Atomic refresh token rotation and reuse detection.
- Individual and global session revocation.
- Google Identity Services authentication.
- Single-use Google authentication challenges.
- User and Admin authorization policies.
- Interactive administrator provisioning CLI.
- Administrative user listing, search, and pagination.
- Temporary and indefinite administrative account locks.
- Administrative session revocation.
- Transactional administrative audit records.
- Independent rejected administrative request auditing.
- Five additional PostgreSQL migrations.
- Authentication, authorization, and security documentation.

### Security

- Added global and endpoint-specific rate limiting.
- Added pre-authentication IP-based request protection.
- Implemented explicit CORS origin allowlists and CSRF controls.
- Centralized secure authentication cookie configuration.
- Added security headers and request size restrictions.
- Added sanitized global exception handling.
- Implemented session revocation after password changes.
- Added transactional cleanup of expired sessions and refresh tokens.

- SHA-256 refresh token hash persistence.
- Database-backed JWT session validation.
- Secure, HttpOnly, SameSite Strict refresh token cookies.
- Refresh request validation header.
- Prevention of automatic email-based external account linking.
- Current email confirmation enforcement for administrators.
- Protection against public administrative privilege assignment.
- Protection of administrator accounts against administrative mutations.
- User-level and session-level concurrency controls.
- Immediate session revocation following administrative locking.
- Restricted administrative response contracts.

### Quality

- Added 142 security hardening test cases.
- Added maintenance concurrency and rollback tests.
- Added simulated-time background worker tests.
- Documented security hardening controls and test scenarios.

- 835 automated tests passing.
- 166 domain unit tests.
- 236 infrastructure unit tests.
- 433 PostgreSQL integration tests.
- Successful Release configuration build.
- Seven applied database migrations.
- 21 database tables.
- Real Google Sign-In development smoke test.
- Manual session management API validation.

### Known Limitations

- Rate limiting remains instance-local.
- Automatic security maintenance is disabled by default.
- Browser security requires frontend end-to-end validation.

- Rate limiting and comprehensive browser security controls
  remain in progress.
- Production email verification and password recovery are pending.
- Security event retention and centralized monitoring are pending.
- Financial API resource ownership enforcement remains pending.
- This development version is not ready for production deployment.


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
