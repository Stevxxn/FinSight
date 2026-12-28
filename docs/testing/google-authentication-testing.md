
# Google Authentication Testing

## Overview

Google authentication was introduced during FinSight v0.3.0
development using Google Identity Services and ASP.NET Core Identity.

The implementation exchanges a validated Google ID token for
FinSight-managed access and refresh tokens.

## Automated Test Results

| Test suite | Passed |
|---|---:|
| GoogleSettingsTests | 9 |
| GoogleChallengeServiceTests | 24 |
| GoogleTokenValidatorTests | 9 |
| GoogleAuthenticationServiceTests | 18 |
| GoogleAuthenticationApiTests | 20 |
| Total | 80 |

## Full Regression Results

| Test project | Passed |
|---|---:|
| FinSight.Domain.Tests | 166 |
| FinSight.Infrastructure.UnitTests | 179 |
| FinSight.Infrastructure.Tests | 282 |
| Total | 627 |

- Failed: 0
- Skipped: 0

## Testing Strategy

Automated integration tests use PostgreSQL through Testcontainers.

A fake Google token validator is registered exclusively in the
integration test environment. Identity, database persistence,
session creation and JWT generation use the real implementations.

HTTP integration tests use ASP.NET Core TestServer.

## Security Validation

The automated tests cover:

- Google client configuration validation.
- Malformed and oversized token rejection.
- Cryptographically generated authentication challenges.
- SHA-256 challenge hash persistence.
- Five-minute challenge expiration.
- Browser binding validation.
- Atomic single-use challenge consumption.
- Concurrent replay rejection.
- Passwordless Google account creation.
- Stable provider subject identification.
- Duplicate email rejection.
- Prevention of automatic account linking.
- Locked account rejection.
- Prevention of MFA bypass.
- Independent authentication sessions.
- Secure and HttpOnly cookies.
- SameSite Strict cookie configuration.
- Refresh token confidentiality.
- Protected endpoint authorization.

## Manual Google Sign-In Test

Date: 2026-12-28

Environment:

- Local ASP.NET Core HTTPS development server.
- Google Identity Services.
- Google OAuth web application client.
- PostgreSQL development database.
- Brave browser.

### Results

| Validation | Result |
|---|---|
| Google authentication | Passed |
| Real Google ID token validation | Passed |
| FinSight login endpoint | HTTP 200 |
| FinSight access token issuance | Passed |
| Session creation | Passed |
| User role assignment | Passed |
| Protected profile endpoint | HTTP 200 |
| Google provider association persistence | Passed |

The initial origin_mismatch error was resolved by registering
the local HTTPS origin in Google Cloud.

The temporary browser testing endpoint and HTML page are not
part of the production authentication implementation.

## Running the Tests

```powershell
dotnet test FinSight.slnx --configuration Release
```

To execute Google-specific integration tests:

```powershell
dotnet test tests/integration/FinSight.Infrastructure.Tests `
    --configuration Release `
    --filter "FullyQualifiedName~Google"
```

## Known Limitations

- Internal email verification is not yet enforced.
- Automatic expired challenge cleanup is pending.
- Additional CSRF protection is pending.
- Authentication rate limiting is pending.
- Concurrent registrations using independent challenges
  require additional coverage.
- Explicit account linking is not implemented.
- Browser integration with the React frontend is pending.

The current implementation is intended for development
and is not yet approved for production deployment.
