# Security Policy

## Project status

FinSight v0.3.0 is a development pre-release. No version is approved for production use or processing real financial records or sensitive personal information.

## Reporting a vulnerability

Contact the repository maintainer privately. Use GitHub private vulnerability reporting if enabled. Do not disclose credentials, personal information or exploit details in public issues. Include the affected version, reproduction steps using synthetic data, and potential impact. Do not test against systems or accounts without authorization.

## Implemented controls

- ASP.NET Core Identity, explicit IdentityV3 PBKDF2 hashing (210,000 iterations), account lockout and password validation.
- HS256 JWT validation, database-backed sessions, hashed refresh tokens, rotation and reuse detection.
- Google ID token validation and single-use browser-bound challenges.
- User/Admin authorization, verified administrator requirements and administrative audit records.
- Secure cookies, explicit HTTPS CORS allowlists, CSRF controls, rate limiting, security headers and sanitized exceptions.
- PostgreSQL integrity constraints, transaction and concurrency tests, loopback-only development database access.
- Configurable security maintenance, disabled by default.
- Dependency auditing and repository secret scanning.

## Secret handling

Never commit credentials, signing keys, API keys, private certificates or local `.env` files. Use .NET User Secrets only for local development and a suitable secret manager for production. Rotate exposed credentials immediately. Do not include raw tokens or passwords in logs, screenshots or reports.

## Production readiness requirements

Mandatory email verification and account recovery, MFA evaluation, stronger compromised-password screening, account enumeration and lockout abuse mitigation, trusted host and proxy configuration, production key management, distributed rate limiting, full browser testing, load testing and independent security review remain outstanding. Financial API ownership and aggregate integrity must be tested before real data is accepted. Rejected administrative event logging is best effort during database outages.

FinSight does not integrate with banking institutions or require banking credentials. Future financial and invoice processing features require additional privacy and upload security controls.

## Audit evidence

See the [v0.3.0 internal security audit](docs/security/security-audit-v0.3.0.md) and [threat model](docs/security/threat-model.md). The final regression passed 989 tests. Dependency and secret scan results are time-sensitive and do not guarantee the absence of vulnerabilities. This is a scoped internal review, not a certification.
