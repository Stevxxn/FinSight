# Security Audit — FinSight v0.3.0

## 1. Executive summary

| Property | Value |
| --- | --- |
| Audit date | December 30, 2026 |
| Implementation commit | `f1fc4f6` |
| Scope | Authentication and authorization |
| Runtime | .NET 10 |
| Database | PostgreSQL 18.7 |
| Classification | Development pre-release |
| Conclusion | Suitable for development release, subject to final repository checks |

This internal, scoped review records automated testing, dependency and secret scanning, selected source-code inspection, database validation and local API verification. It is not an independent security certification or approval for production deployment.

## 2. Authentication and authorization controls

- ASP.NET Core Identity with a minimum password length of 15 characters, a maximum of 128 and a provisional common-password blocklist.
- IdentityV3 password hashing explicitly configured with 210,000 PBKDF2 iterations. The current implementation uses HMAC-SHA512 and independent salts.
- Five failed password attempts trigger a 15-minute automatic account lockout.
- Google ID token validation and five-minute, single-use, browser-bound challenges. No automatic linking solely by matching email addresses.
- User and Admin roles; public registration assigns User only. Administrative endpoints require a verified administrator. Promotion uses a controlled CLI workflow.
- Administrative locking, session revocation and audit records. Administrative operations protect administrator accounts from targeting through the API.
- Financial resource ownership must be independently enforced and tested when financial endpoints are implemented.

### JWT and sessions

| Control | Configuration |
| --- | --- |
| Signing algorithm | HS256 |
| Minimum signing key length | 256 bits |
| Issuer / audience | FinSight / FinSight.Api |
| Access token lifetime | 15 minutes |
| Clock skew | 30 seconds |
| Refresh token entropy | 256 bits |
| Refresh token lifetime | 7 days |
| Absolute session lifetime | 30 days |
| Refresh token persistence | SHA-256 hash |

JWT validation requires signature, issuer, audience, expiration and the permitted algorithm. Database-backed validation checks session ownership, active session state, account locks and current role membership. Refresh token rotation, replay detection and family revocation use transactional database operations and locking. Multiple independent sessions are supported.

### HTTP defensive controls

- Secure, HttpOnly, SameSite Strict authentication cookies with restricted paths.
- Explicit HTTPS CORS origins and browser request checks using Origin, Fetch Metadata and custom headers.
- Pre-authentication IP rate limiting and endpoint-specific rate limiting.
- HTTPS redirection, production HSTS configuration, security headers and request size limits.
- Sanitized exception responses and disabled Kestrel server identification header.
- Administrative security event logging, with best-effort delivery for rejected requests.

### Security maintenance

| Setting | Default |
| --- | --- |
| Enabled | False |
| Interval | 60 minutes |
| Session retention | 30 days |
| Security event retention | 90 days |
| Batch size | 100 |

Maintenance removes expired challenges, eligible inactive sessions and their refresh token families, and expired security events. Administrative audit records are not automatically deleted. The worker is disabled by default to prevent unintended deletion before deployment configuration.

## 3. Final regression

Release configuration with coverage collection enabled:

| Suite | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Domain Unit Tests | 166 | 0 | 0 |
| Infrastructure Unit Tests | 245 | 0 | 0 |
| Infrastructure Integration Tests | 578 | 0 | 0 |
| **Total** | **989** | **0** | **0** |

Total elapsed time: 113.4 seconds. Exit code: 0. Integration tests use isolated PostgreSQL containers. The suite exercises authentication failures, authorization, token replay, concurrent operations, rollback, session revocation, administrative locking and maintenance. All 15 global exception tests and four dedicated password hashing tests passed.

## 4. Code coverage

| Suite | Line coverage | Branch coverage | Covered / valid lines | Covered / valid branches |
| --- | ---: | ---: | ---: | ---: |
| Domain Unit | 91.58% | 89.44% | 566 / 618 | 178 / 199 |
| Infrastructure Unit | 4.70% | 22.57% | 614 / 13048 | 212 / 939 |
| Infrastructure Integration | 92.75% | 58.80% | 13309 / 14348 | 858 / 1459 |

Reports have overlapping assemblies and different denominators; percentages must not be averaged. Infrastructure unit coverage includes persistence and generated migration code primarily exercised by integration tests. Branch coverage remains an improvement opportunity. Class summaries excluding compiler-generated async state machines do not represent complete asynchronous method coverage. Coverage does not establish absence of vulnerabilities.

## 5. Dependencies and repository security

The direct and transitive NuGet audit reported no known vulnerable packages at the time of execution. The deprecation audit identified xUnit v2 as legacy; migration to xUnit v3 is deferred to the dedicated quality milestone.

Gitleaks 8.30.1 reported no leaks in 12 reachable commits or the exported tracked-source snapshot (approximately 1.48 MB and 1.47 MB respectively). Sensitive filename checks found no matches, `.env` was ignored, and Git integrity checks completed without corruption errors. Unreachable blobs and tags were reported and retained. These scans do not cover every possible secret or all unreachable objects. The final candidate requires another scan after documentation changes. Dependency results are time-sensitive.

## 6. Database and local API verification

The development PostgreSQL container was healthy, all seven migrations were applied, and EF Core reported no pending model changes. Integration tests exercise constraints, persistence, transactions and concurrency.

Local API verification included email/password authentication, a real Google sign-in, session operations and HTTP request restrictions. Full browser regression, production deployment and load testing were not performed.

## 7. Findings

| ID | Finding | Disposition |
| --- | --- | --- |
| SEC-001 | Email verification not enforced for ordinary accounts | Open; production prerequisite |
| SEC-002 | Wildcard AllowedHosts | Open; deployment prerequisite |
| SEC-003 | CORS behavior during exceptions | Validated in automated tests |
| SEC-004 | Explicit password hashing configuration | Implemented and tested |
| SEC-005 | In-memory rate limiting | Deferred; multi-instance prerequisite |

SEC-003: Three added cases verify trusted, untrusted and absent origins during exception responses. All 15 exception tests passed.

SEC-004: Four dedicated tests verify effective hashing options, independent salts, incorrect password rejection and rehash requirements for a 100,000-iteration hash. Persistence of automatic rehashing during a real login was not independently verified. The regression duration is not an authentication performance benchmark.

## 8. Remaining limitations

- Mandatory email verification and password recovery before real-user onboarding.
- MFA, explicit external account linking and stronger compromised-password screening.
- Account enumeration, email squatting and lockout abuse mitigation.
- Production host allowlist, reverse-proxy configuration, secret management and key rotation.
- Distributed rate limiting and centralized monitoring.
- Full browser-based authentication regression and authentication load testing.
- Independent penetration testing and production deployment verification.
- Guaranteed security event delivery during database outages.
- Early HTTP rejection responses may bypass middleware or omit CORS headers.
- Maintenance throughput and backlog monitoring for larger deployments.

## 9. Release decision

The available evidence supports a development pre-release after final repository verification. Production deployment and onboarding of real users remain outside this release scope. This is a selected internal review, not an exhaustive audit. No further functional changes are proposed for this milestone based on the available evidence.

## 10. Reproduction commands

Run from the repository root with the development configuration and Docker available:

```powershell
dotnet test FinSight.slnx -c Release --collect "XPlat Code Coverage"
dotnet list FinSight.slnx package --vulnerable --include-transitive
dotnet list FinSight.slnx package --deprecated
gitleaks git . --log-opts="--all" --redact=100
git fsck --full
```

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
dotnet ef migrations list --project src/backend/FinSight.Infrastructure --startup-project src/backend/FinSight.Api --context FinSightDbContext
dotnet ef migrations has-pending-model-changes --project src/backend/FinSight.Infrastructure --startup-project src/backend/FinSight.Api --context FinSightDbContext
```
