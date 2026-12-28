
# Authentication Endpoint Testing

## Overview

This document describes the integration testing strategy
for FinSight's registration, login, and authenticated
user profile endpoints.

## Testing Environment

- .NET 10
- ASP.NET Core Identity
- ASP.NET Core TestHost
- xUnit
- PostgreSQL 18.7
- Testcontainers
- Entity Framework Core
- JWT Bearer Authentication

The integration tests execute the actual authentication
controllers and services against an isolated PostgreSQL
container.

## Endpoints Under Test

| Method | Endpoint | Authentication |
|--------|----------|----------------|
| POST | /api/auth/register | Anonymous |
| POST | /api/auth/login | Anonymous |
| GET | /api/auth/me | JWT Bearer |

## Registration Testing

- Successful user registration.
- Password hashing and persistence.
- Duplicate email rejection.
- Case-insensitive email uniqueness.
- Invalid email rejection.
- Weak password rejection.
- Maximum password length validation.
- Prevention of administrator role injection.
- Registration without automatic session creation.

## Login Testing

- Successful credential validation.
- JWT access token generation.
- Authentication session persistence.
- Refresh token hash persistence.
- Secure refresh token cookie attributes.
- Prevention of refresh token exposure in JSON.
- Invalid credential rejection.
- Consistent authentication error responses.
- Account lockout after five failed attempts.
- Independent sessions across multiple devices.

## Authenticated Profile Testing

- Successful profile retrieval.
- Unauthorized access without a JWT.
- Rejection of malformed access tokens.
- Prevention of sensitive user information exposure.

## Manual Validation

The development API was manually tested using Postman
over HTTPS.

The registration, login, and authenticated profile
retrieval workflow was successfully completed.

## Test Results

| Test Suite | Passed |
|------------|-------:|
| Domain Unit Tests | 166 |
| Infrastructure Unit Tests | 161 |
| Infrastructure Integration Tests | 220 |
| Total | 547 |

- New authentication endpoint tests: 25
- Failed tests: 0
- Skipped tests: 0
- Release build: Successful
- Reported build warnings: 0

## Running the Tests

```powershell
dotnet test FinSight.slnx --configuration Release
```

To execute only authentication endpoint tests:

```powershell
dotnet test tests/integration/FinSight.Infrastructure.Tests `
    --configuration Release `
    --filter "FullyQualifiedName~AuthenticationEndpointTests"
```

## Current Limitations

- Google authentication is not implemented yet.
- Refresh token rotation is pending.
- Session management endpoints are pending.
- Email verification is not enforced.
- Password recovery is not implemented.
- CSRF protection requires further implementation.
- Authentication timing differences require mitigation.
- Additional concurrency and rollback tests are required.
- Browser-specific cookie behavior requires validation.

These tests establish a functional authentication
baseline but do not constitute a complete security audit.
