# Security Hardening Testing

## Overview

FinSight v0.3.0 introduces additional security controls
for authentication, session management and API protection.

## Test Coverage

| Security component | Test cases |
| --- | ---: |
| Rate limiting | 16 |
| Browser security and CORS | 50 |
| Security headers | 13 |
| Global exception handling | 12 |
| Password change | 22 |
| Security maintenance | 27 |
| Background maintenance worker | 2 |
| Total | 142 |

## Rate Limiting

- Global and endpoint-specific request limits.
- Pre-authentication IP-based protection.
- Authenticated user-based partitioning.
- HTTP 429 responses with Retry-After.
- Protection against repeated authentication attempts.

## Browser Security

- Explicit HTTPS origin allowlists.
- Credential-aware CORS configuration.
- Custom request headers for authentication mutations.
- Cross-site request rejection.
- Secure, HttpOnly and SameSite Strict cookies.

## API Hardening

- Security response headers.
- Request body, header and request line size limits.
- Production HSTS configuration.
- Sanitized exception responses.
- Request cancellation handling.

## Password Change

- Current password verification.
- Password policy enforcement.
- Account lockout protection.
- Revocation of all existing authentication sessions.
- Transactional password updates and session revocation.
- Concurrent request protection.

## Security Maintenance

| Data | Retention policy |
| --- | --- |
| Google authentication challenges | Until expiration |
| Authentication sessions | 30 days after expiration or revocation |
| Refresh token families | Same retention as their session |
| Administrative security events | 90 days |
| Administrative audit entries | No automatic deletion |

Maintenance runs at configurable intervals, with a
default interval of 60 minutes and a batch size of 100.

The maintenance service uses PostgreSQL transactions,
row-level locking and SKIP LOCKED to coordinate session
cleanup. Refresh token chains are removed in dependency
order to preserve foreign key integrity.

## Test Environment

Integration tests use isolated PostgreSQL containers.
Time-dependent scenarios use controlled time providers.
The background worker is tested using FakeTimeProvider.

No development database records are deleted by these tests.

## Known Limitations

- Rate limiting is currently instance-local.
- Distributed deployments require shared rate limiting.
- Reverse proxy configuration requires additional review.
- Browser integration requires end-to-end frontend tests.
- The worker initialization test uses a short real-time wait.
- Maintenance batches limit sessions, not individual tokens.
- Automatic maintenance remains disabled by default.
- Email verification and password recovery are required
  before production onboarding.

## Verification

Targeted test suites completed successfully.
The complete regression suite and final security audit
are performed separately before the v0.3.0 release.
