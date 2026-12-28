
# JWT Authentication Testing

## Overview

This document describes the automated validation of FinSight's
JWT authentication infrastructure, including cryptographic
validation, session enforcement, and role-based authorization.

## Test Results

| Test Suite | Tests | Passed | Failed |
|---|---:|---:|---:|
| Domain Unit Tests | 166 | 166 | 0 |
| Infrastructure Unit Tests | 161 | 161 | 0 |
| Infrastructure Integration Tests | 195 | 195 | 0 |
| Total | 522 | 522 | 0 |

All tests passed without skipped cases.

## JWT Test Distribution

| Test Class | Tests |
|---|---:|
| JwtSettingsTests | 16 |
| JwtAccessTokenGeneratorTests | 29 |
| JwtSessionValidatorTests | 20 |
| JwtAuthenticationTests | 11 |
| Total | 76 |

## Security Validation

- HS256 signature generation and validation.
- Minimum signing key size of 256 bits.
- Issuer and audience validation.
- Mandatory signed tokens and expiration.
- Fifteen-minute access token lifetime.
- Thirty-second clock skew.
- Session-bound access token expiration.
- Rejection of unsigned and tampered tokens.
- Rejection of unexpected signing algorithms.
- Rejection of expired and malformed tokens.
- Session ownership validation.
- Session revocation enforcement.
- Account lockout enforcement.
- Database-backed role validation.
- Role change detection.
- Authentication required by default.

## HTTP Integration Testing

ASP.NET Core TestHost is used to exercise the actual
JWT authentication and authorization middleware.

PostgreSQL is provided by Testcontainers.

The HTTP tests verify successful authentication,
unauthorized requests, and forbidden access.

Test endpoints exist exclusively in the isolated test host.

## Dependency Audit

The NuGet vulnerability audit reported no known vulnerable
packages across the seven solution projects at the time
of testing.

## Running the Tests

From the repository root:

    dotnet build FinSight.slnx --configuration Release

    dotnet test FinSight.slnx --configuration Release --no-build

To execute only JWT-related tests:

    dotnet test FinSight.slnx --configuration Release --filter "FullyQualifiedName~Jwt"

## Limitations

These tests validate the JWT infrastructure and isolated
authentication middleware.

They do not yet cover the complete production API startup,
user registration, password login, Google authentication,
refresh token rotation services, or session management endpoints.

The dependency audit and automated tests do not constitute
a comprehensive production security assessment.
