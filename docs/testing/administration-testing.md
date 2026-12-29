# Administrative Security Testing

## Overview

FinSight implements role-based authorization, controlled administrator provisioning, administrative account management, session revocation, and persistent security auditing.

Administrative privileges do not grant access to other users' financial records.

## Administrator Provisioning

Administrators are provisioned through an interactive command-line interface.

```powershell
dotnet run --project src/backend/FinSight.Api -- admin promote
```

Provisioning requires:

- An existing user account.
- A confirmed email address.
- An unlocked account.
- An explicit administrative reason.
- Interactive confirmation.

Successful promotion revokes existing authentication sessions and creates a persistent administrative audit entry.

Public registration cannot assign administrative privileges.

## Administrative Endpoints

| Method | Endpoint |
|---|---|
| GET | `/api/admin/users` |
| GET | `/api/admin/users/{id}` |
| POST | `/api/admin/users/{id}/lock` |
| POST | `/api/admin/users/{id}/unlock` |
| POST | `/api/admin/users/{id}/revoke-sessions` |

All administrative endpoints require an authenticated administrator with a confirmed email address.

## Account Protection

The implementation supports:

- Temporary administrative account locks.
- Indefinite administrative account locks.
- Automatic expiration of temporary locks.
- Independent ASP.NET Core Identity lockout.
- Immediate session and token revocation.
- Protection of administrator accounts against administrative mutations.
- Transactional consistency and concurrency control.

Unlocking an account does not restore previously revoked sessions.

## Audit Architecture

Successful administrative mutations are recorded in `administrative_audit` within the same database transaction as the corresponding operation.

Rejected HTTP requests are recorded independently in `administrative_security_events`.

Supported rejection status codes:

| Status | Meaning |
|---|---|
| 400 | Invalid request |
| 401 | Authentication required or invalid |
| 403 | Forbidden operation |
| 404 | Requested account not found |
| 409 | State conflict |

Security events contain controlled operation names, HTTP status codes, UTC timestamps, and optional actor and requested target identifiers.

Passwords, access tokens, refresh tokens, request bodies, and financial records are excluded from security events.

## Validation Strategy

Testing includes:

- Administrative entity validation.
- Administrator provisioning.
- Role enforcement.
- Current email confirmation verification.
- Pagination and account search.
- Sensitive property exclusion.
- Temporary and indefinite account locks.
- Session and token invalidation.
- Concurrent administrative operations.
- Transaction rollback.
- Successful administrative auditing.
- Rejected request auditing.
- PostgreSQL migration validation.

Integration tests use isolated PostgreSQL containers through Testcontainers.

## Regression Results

| Test suite | Passed |
|---|---:|
| Domain unit tests | 166 |
| Infrastructure unit tests | 236 |
| Infrastructure integration tests | 433 |
| Total | 835 |

- Failed: 0
- Skipped: 0
- Pass rate: 100%

## Database Validation

The development database contains seven applied migrations and 21 tables.

Administrative persistence includes:

- `administrative_locks`
- `administrative_audit`
- `administrative_security_events`

## Known Limitations

- Rejected request auditing is best-effort when database persistence is unavailable.
- Security events record HTTP outcomes rather than detailed internal rejection reasons.
- Unmatched routes, unexpected exceptions, and rejected CLI operations are outside the current HTTP audit scope.
- Audit retention and rate limiting require additional implementation.
- Production email verification and account recovery remain pending.
- Successful regression testing does not constitute production security certification.
