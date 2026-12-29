
# Authentication and Authorization Architecture

## Overview

FinSight v0.3.0 introduces authentication, authorization,
user identity management, and secure session management.

The implementation follows Clean Architecture principles
and uses ASP.NET Core Identity as the foundation for
user management.

## Authentication Methods

- Email and password authentication.
- Google authentication through OpenID Connect.
- Internal FinSight access and refresh tokens.

Google credentials must be validated using established
authentication libraries.

External identities must be identified by their provider
and stable provider-specific subject identifier.

Existing accounts must not be automatically linked
based solely on matching email addresses.

## Architecture

```mermaid
flowchart TD
    Client[Client Application]
    Google[Google Identity Provider]
    API[ASP.NET Core API]
    APP[Application Services]
    Identity[ASP.NET Core Identity]
    Tokens[Token Service]
    DB[(PostgreSQL)]

    Client --> API
    Client --> Google
    API --> Google
    API --> APP
    APP --> Identity
    APP --> Tokens
    Identity --> DB
    Tokens --> DB
```

## Password Policy

- Minimum length: 15 characters.
- Maximum length: 128 characters.
- Passphrases are supported.
- Spaces and Unicode characters are permitted.
- No mandatory character composition rules.
- Common passwords must be rejected.
- Password hashing is delegated to ASP.NET Core Identity.
- Plaintext passwords must never be persisted or logged.

## Account Protection

- Five failed login attempts before temporary lockout.
- Temporary lockout duration of 15 minutes.
- Authentication endpoint rate limiting (pending implementation).
- Generic authentication failure responses.
- Email verification infrastructure prepared for future use.
- Mandatory email verification before production deployment.

## Authorization

FinSight defines two initial application roles:

- User
- Admin

Public registration always assigns the User role.

Administrative privileges must never be assigned
through public registration requests.

Administrators may manage user accounts and revoke sessions,
but must not receive unrestricted access to private
financial information.

Administrative account provisioning must use a controlled
process without hardcoded credentials.

## Access Tokens

- Format: JSON Web Token (JWT).
- Signing algorithm: HS256.
- Minimum signing key size: 256 bits.
- Lifetime: 15 minutes.
- Clock skew: 30 seconds.

Token validation must include:

- Signature.
- Issuer.
- Audience.
- Expiration.
- Expected signing algorithm.
- Required identity and session claims.

Sensitive financial information must not be included
in access token claims.

## Refresh Tokens

- Cryptographically secure random values.
- Lifetime: seven days.
- SHA-256 hashes persisted in PostgreSQL.
- Plaintext refresh tokens must never be stored.
- Single-use token rotation.
- Reuse detection.
- Individual and global session revocation.
- Atomic token consumption and replacement.

Consumed token records must be retained for an appropriate
period to support reuse detection.

## Session Management

Multiple concurrent sessions are supported.

Each session belongs to exactly one user and may contain
multiple historical refresh token records.

The absolute session lifetime is 30 days.

Refresh token renewal must not extend a session beyond
its absolute expiration.

Session revocation must prevent future token renewal.

Immediate access token invalidation requires server-side
session validation or an equivalent revocation mechanism.

## Core Authentication Data Model

```mermaid
erDiagram
    USERS ||--o{ AUTH_SESSIONS : owns
    AUTH_SESSIONS ||--o{ REFRESH_TOKENS : contains

    AUTH_SESSIONS {
        uuid id PK
        uuid user_id FK
        timestamp created_at_utc
        timestamp expires_at_utc
        timestamp revoked_at_utc
    }

    REFRESH_TOKENS {
        uuid id PK
        uuid session_id FK
        string token_hash UK
        timestamp created_at_utc
        timestamp expires_at_utc
        timestamp consumed_at_utc
        timestamp revoked_at_utc
    }
```

This diagram represents the core session and refresh token relationships.

## Browser Security

The future React frontend must avoid storing authentication
tokens in localStorage.

The proposed browser strategy uses short-lived access
tokens in memory and refresh tokens in Secure, HttpOnly
cookies with an appropriate SameSite policy.

Cookie-based authentication operations must include
appropriate CSRF protection.

CORS must use explicitly allowed origins.

## Secrets Management

Local development secrets are managed through
.NET User Secrets.

Production secrets must be provided through a secure
deployment-specific secret management mechanism.

JWT signing keys, Google client secrets, database
passwords, and authentication tokens must never be
committed to version control.

## Testing Strategy

Authentication tests must cover:

- Successful and unsuccessful registration.
- Password policy enforcement.
- Duplicate user registration.
- Successful and unsuccessful login.
- Account lockout.
- JWT validation and expiration.
- Refresh token rotation.
- Concurrent refresh requests.
- Refresh token reuse detection.
- Session expiration and revocation.
- Role-based authorization.
- Privilege escalation prevention.
- Cross-user access prevention.
- External identity validation and account linking.

Existing financial domain and persistence tests
must continue to pass.

## Current Limitations

Authentication and authorization are implemented and validated in development. Additional security hardening remains in progress.

Mandatory email verification, password recovery,
production secret management, and comprehensive
security validation remain production release requirements.

## Identity Foundation Implementation

Status: Implemented and verified in development.

The current implementation includes:

- ASP.NET Core Identity with GUID-based user identifiers.
- Entity Framework Core Identity stores.
- PostgreSQL persistence.
- Custom password validation.
- Password hashing through ASP.NET Core Identity.
- Account lockout configuration.
- Data Protection service registration.
- Unique normalized email database index.
- User and Admin role initialization.
- Startup integration before accepting HTTP requests.

### Database Migration

The following migration enforces normalized email uniqueness:

`20261227222757_EnforceUniqueNormalizedEmail`

The migration was applied successfully to the development
database and verified through PostgreSQL system catalogs.

### Verification

The Identity foundation is covered by 35 integration tests.

The complete FinSight regression suite contains 257 passing
tests.

See [Identity Security Testing](../testing/identity-testing.md)
for test details and current limitations.

### Deployment Considerations

Database migrations must be applied before API startup.

Role initialization is sequentially idempotent but does not
yet coordinate concurrent startup across multiple replicas.

No administrator accounts or default credentials are
created automatically.

Production Data Protection key persistence and protection
must be configured before deployment.

## JWT Access Token Implementation

FinSight implements JWT Bearer authentication using ASP.NET Core.

### Token Configuration

| Property | Value |
|---|---|
| Signing algorithm | HS256 |
| Minimum signing key size | 256 bits |
| Issuer | FinSight |
| Audience | FinSight.Api |
| Access token lifetime | 15 minutes |
| Clock skew | 30 seconds |
| Token type | Bearer |

Signing keys are supplied through secure configuration
and must never be committed to source control.

### Application Contracts

The Application layer defines:

- IAccessTokenGenerator
- AccessTokenResult

The Infrastructure layer implements these contracts without
introducing infrastructure dependencies into the Application layer.

### Token Claims

- sub: User identifier.
- sid: Authentication session identifier.
- jti: Unique access token identifier.
- iat: Issued-at timestamp.
- nbf: Not-before timestamp.
- exp: Expiration timestamp.
- role: Assigned application roles.
- iss: Token issuer.
- aud: Token audience.

### Session Enforcement

Cryptographic token validation is followed by a database-backed
authentication session validation.

Protected requests require:

- An existing authentication session.
- A matching session owner.
- An active and non-revoked session.
- A non-locked user account.
- Token roles matching current database role assignments.

This approach allows revoked sessions and outdated role claims
to be rejected before the access token expires.

### Authorization

Authentication is required by default through an authorization
fallback policy.

Public endpoints must explicitly allow anonymous access.

Administrative endpoints require the Admin role and a currently confirmed email address.

### Automated Validation

The JWT implementation introduces 76 automated tests,
bringing the complete FinSight test suite to 522 passing tests.

See [JWT Authentication Testing](../testing/jwt-testing.md)
for test coverage details and limitations.

## Session and Refresh Token Infrastructure

FinSight implements persistent authentication sessions
and refresh tokens using PostgreSQL.

### Session Security

- Absolute session lifetime of 30 days.
- Independent sessions for multiple devices.
- Session expiration and revocation tracking.
- Optional IP address and user agent metadata.
- Optimistic concurrency control using PostgreSQL xmin.

### Refresh Token Security

- Cryptographically secure 256-bit random tokens.
- Base64URL encoding.
- SHA-256 token hash persistence.
- Seven-day refresh token lifetime.
- Expiration bounded by the parent session.
- Token consumption and replacement tracking.
- Same-session replacement constraints.

Raw refresh tokens are never persisted in the database.

Transactional token replacement, refresh token rotation, and reuse detection are implemented.

Database migration:

`20261228010334_AddAuthenticationSessionsAndRefreshTokens`

See [Session and Token Testing](../testing/session-token-testing.md).

## Registration and Login Implementation

FinSight provides email and password authentication
through ASP.NET Core Identity.

### Registration

Registration creates a new user and assigns the default
User role within a database transaction.

Public registration cannot assign administrative roles.

Passwords are validated and hashed using the configured
ASP.NET Core Identity password infrastructure.

### Login

Successful authentication creates an independent session,
generates a JWT access token, and issues a refresh token.

Access tokens are returned in the JSON response.
Refresh tokens are delivered through an HTTP-only cookie.

### Refresh Cookie Configuration

- Name: __Secure-FinSight.RefreshToken
- HttpOnly: true
- Secure: true
- SameSite: Strict
- Path: /api/auth

### Implemented Endpoints

| Method | Endpoint |
|--------|----------|
| POST | /api/auth/register |
| POST | /api/auth/login |
| GET | /api/auth/me |

### Authentication Status

The registration and login implementation has been
validated through 25 additional integration tests.

The complete solution currently contains 547 passing
automated tests.

See [Authentication Endpoint Testing](../testing/authentication-endpoint-testing.md).

## Google Authentication Implementation

FinSight supports Google Sign-In through Google Identity Services.

### Authentication Flow

1. The browser requests a new authentication challenge.
2. The API generates a nonce and an independent browser binding.
3. Only SHA-256 hashes are persisted in PostgreSQL.
4. The browser receives the nonce and a secure binding cookie.
5. Google authenticates the user and returns an ID token.
6. FinSight validates the Google token and its claims.
7. The authentication challenge is consumed atomically.
8. ASP.NET Core Identity resolves the Google provider subject.
9. A new account is created when appropriate.
10. FinSight issues its own access and refresh tokens.

### Endpoints

| Method | Endpoint | Authentication |
|---|---|---|
| POST | /api/auth/google/challenge | Anonymous |
| POST | /api/auth/google | Anonymous |

### Configuration

The Google OAuth client ID is configured through:

- Development: ASP.NET Core User Secrets.
- Deployment: Google__ClientId environment variable.

The Google client secret is not required for the implemented
Google Identity Services ID token authentication flow.

### Account Management

Google accounts are identified using the provider subject
rather than the email address alone.

Automatic linking with existing local accounts is prohibited.

New Google users receive the User role and do not require
a local password.

Internal email confirmation remains independent from Google's
email verification status.

### Challenge Security

- Nonce entropy: 256 bits.
- Browser binding entropy: 256 bits.
- Challenge lifetime: 5 minutes.
- Storage: SHA-256 hashes.
- Consumption: atomic PostgreSQL deletion.
- Cookie: Secure, HttpOnly and SameSite Strict.

### Persistence

Migration:

20261228061734_AddGoogleAuthenticationChallenges

New table:

google_auth_challenges

### Verification

- 80 Google-specific automated tests passed.
- 627 full regression tests passed.
- Real Google Sign-In smoke test passed.
- Protected endpoint authorization verified.

Additional production security controls will be implemented
during subsequent v0.3.0 development phases.

## Refresh Token Rotation and Session Management Implementation

Refresh tokens are generated using a cryptographically secure random number generator and persisted exclusively as SHA-256 hashes.

Each refresh operation executes within a PostgreSQL transaction and acquires a row-level lock on the associated authentication session.

### Rotation Workflow

1. Validate the refresh token format.
2. Locate the associated authentication session using the token hash.
3. Begin a database transaction.
4. Acquire an exclusive row-level lock on the user, followed by the session.
5. Validate session status, token status, expiration, and user eligibility.
6. Detect previously consumed refresh tokens.
7. Generate and persist a replacement refresh token.
8. Mark the previous token as consumed.
9. Commit the transaction.
10. Return a new access token and refresh token cookie.

### Rotation Sequence

```mermaid
sequenceDiagram
    participant Client
    participant API
    participant Service
    participant PostgreSQL

    Client->>API: POST /api/auth/refresh
    API->>Service: Validate refresh token
    Service->>PostgreSQL: Begin transaction
    Service->>PostgreSQL: Lock user, then authentication session

    alt Consumed token detected
        Service->>PostgreSQL: Revoke session and token family
        Service->>PostgreSQL: Commit transaction
        Service-->>API: Authentication failure
        API-->>Client: 401 Unauthorized
    else Valid refresh token
        Service->>PostgreSQL: Insert replacement token
        Service->>PostgreSQL: Consume previous token
        Service->>PostgreSQL: Commit transaction
        Service-->>API: Authentication result
        API-->>Client: New access token and secure cookie
    else Invalid or expired token
        Service-->>API: Authentication failure
        API-->>Client: 401 Unauthorized
    end
```

### Session Management Endpoints

| Method | Endpoint | Authentication |
|---|---|---|
| POST | `/api/auth/refresh` | Refresh token cookie |
| GET | `/api/auth/sessions` | Bearer JWT |
| POST | `/api/auth/logout` | Bearer JWT |
| POST | `/api/auth/logout-all` | Bearer JWT |
| DELETE | `/api/auth/sessions/{id}` | Bearer JWT |

Session operations enforce ownership restrictions. Users cannot retrieve or revoke sessions belonging to other accounts.

### Refresh Token Cookie

The refresh token is transported using the `__Secure-FinSight.RefreshToken` cookie.

Cookie attributes:

- HttpOnly
- Secure
- SameSite=Strict
- Path=/api/auth
- Explicit expiration

Refresh requests must include the `X-FinSight-Request: refresh` header.

This header provides an additional request validation mechanism but does not replace a complete browser security configuration.

### Session Revocation

Revocation invalidates the authentication session and its associated refresh tokens.

JWT session validation checks the current database state, preventing subsequent authenticated requests from using revoked sessions.

### Transaction and Concurrency Guarantees

Database transactions ensure that token rotation and session revocation are atomic under the tested failure scenarios.

Row-level locking serializes conflicting operations targeting the same authentication session.

Refresh operations for the same user are serialized by the user-level lock. Operations for different users may execute concurrently.

### Verification

The implementation passed 47 new automated tests and 15 manual API checks.

The complete FinSight regression suite passed all 674 automated tests.

See [Session Management and Refresh Token Testing](../testing/session-management-testing.md) for detailed results and remaining limitations.


## Administrative Authorization and Account Management

### Authorization Policies

FinSight defines the following named authorization policies:

| Policy | Requirements |
|---|---|
| AuthenticatedUser | Authenticated User or Admin |
| AdministratorOnly | Authenticated Admin with confirmed email |

Administrative authorization validates the current email
confirmation state against PostgreSQL.

Public registration cannot assign administrative privileges.

### Administrator Provisioning

Administrators are provisioned through an interactive CLI:

    dotnet run --project src/backend/FinSight.Api -- admin promote

Provisioning requires an existing account, confirmed email,
an unlocked account, an administrative reason, and explicit
operator confirmation.

Successful promotion revokes existing sessions and creates
a persistent audit entry.

No default administrator accounts or passwords are created.

### Administrative Endpoints

| Method | Endpoint |
|---|---|
| GET | /api/admin/users |
| GET | /api/admin/users/{id} |
| POST | /api/admin/users/{id}/lock |
| POST | /api/admin/users/{id}/unlock |
| POST | /api/admin/users/{id}/revoke-sessions |

Administrative privileges do not grant unrestricted access
to private financial records.

Administrator accounts are protected against administrative
account mutations through these endpoints.

### Administrative Account Locks

Administrative locks are independent from automatic Identity
lockout and support temporary and indefinite restrictions.

Account locking revokes existing authentication sessions
and associated refresh tokens.

Expiration or removal of an administrative lock does not
restore previously revoked sessions.

### Concurrency Control

Security-sensitive operations use PostgreSQL transactions
and row-level locks.

Operations requiring both user and session locks acquire
the user lock before the session lock.

Administrative operations involving multiple users acquire
user locks in deterministic identifier order.

### Administrative Audit Architecture

Successful administrative mutations are persisted in
administrative_audit within the operation transaction.

Rejected administrative HTTP requests are persisted in
administrative_security_events through an independent
database scope.

Rejected request auditing records controlled operation names,
HTTP status codes, UTC timestamps, and optional actor and
requested target identifiers.

Rejected request auditing is best-effort during database
failures. It does not replace centralized security monitoring.

### Database Migrations

- 20261229022810_AddAdministrativeSecurity
- 20261229052452_AddAdministrativeSecurityEvents

The development database contains seven applied migrations
and 21 tables.

### Verification

The complete regression suite contains 835 passing tests.

See [Administrative Security Testing](../testing/administration-testing.md).

### Remaining Security Requirements

- Authentication and administrative endpoint rate limiting.
- Complete browser CSRF and CORS configuration.
- Security event retention and monitoring.
- Audit persistence failure testing.
- Production email verification and password recovery.
- Production deployment security validation.
