
# Identity Security Testing

## Overview

FinSight uses ASP.NET Core Identity for user management,
password security, account lockout, and role management.

Identity integration tests run against a real PostgreSQL
instance provisioned through Testcontainers.

The development database is not used by automated tests.

## Test Coverage

| Test suite | Tests |
|---|---:|
| Identity configuration | 4 |
| Password validation | 12 |
| Password hashing | 4 |
| User management | 4 |
| Account lockout | 3 |
| Email integrity | 4 |
| Role initialization | 4 |
| **Total** | **35** |

## Password Security

The tests verify:

- Minimum password length of 15 characters.
- Maximum password length of 128 characters.
- Support for passphrases.
- Rejection of blocked passwords.
- Rejection of repeated-character passwords.
- Rejection of passwords matching user identity.
- Password hashing instead of plaintext storage.
- Different hashes for identical passwords.
- Correct and incorrect password verification.

## Account Security

The tests verify:

- Case-insensitive email lookup.
- Unique email validation.
- Identity property persistence.
- Support for users without local passwords.
- Account lockout after five failed attempts.
- A lockout duration of 15 minutes.
- Rejection of sign-in attempts during lockout.
- Reset of failed attempts after successful sign-in.

## Database Integrity

PostgreSQL enforces a unique index on NormalizedEmail.

Integration tests verify:

- Physical existence of the unique index.
- Rejection of duplicate normalized email addresses.
- Acceptance of different email addresses.
- Concurrent insert protection.

The unique index permits null values. Email presence and
normalization remain application-level responsibilities.

## Role Initialization

FinSight initializes two required roles:

- User
- Admin

Tests verify:

- Creation of required roles.
- Sequential initialization idempotency.
- Preservation of existing roles.
- Absence of automatically created users.
- Absence of automatic role assignments.

Role initialization runs before the API accepts requests.

## Manual API Verification

The following checks were completed successfully:

- HTTPS API startup.
- Health endpoint response.
- Creation of required roles.
- Role persistence after application shutdown.
- Repeated startup without additional role inserts.
- No default administrator accounts.

## Regression Testing

| Test category | Passed |
|---|---:|
| Domain unit tests | 166 |
| Persistence integration tests | 56 |
| Identity integration tests | 35 |
| **Total** | **257** |

All tests passed without failures or skipped tests.

## Running Tests

From the repository root:

```powershell
dotnet build FinSight.slnx --configuration Release

dotnet test FinSight.slnx --configuration Release --no-build
```

Docker must be running before executing integration tests.

## Current Limitations

- The password blocklist is preliminary.
- Password length currently uses UTF-16 code units.
- Email confirmation is not enforced yet.
- Password recovery is not implemented.
- JWT authentication is not implemented yet.
- Refresh token rotation is not implemented yet.
- Google authentication is not implemented yet.
- Role initialization assumes a single application instance.
- Production administrator provisioning remains pending.
- Authorization and financial resource ownership policies
  remain pending.

These limitations will be addressed in subsequent
authentication and authorization development stages.
