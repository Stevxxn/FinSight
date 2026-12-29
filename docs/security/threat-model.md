
# FinSight Threat Model

## Scope

Authentication and authorization architecture for
FinSight v0.3.0.

## Methodology

STRIDE threat modeling is used to identify security
risks and define appropriate mitigation strategies.

## Protected Assets

- User identities.
- Password hashes.
- JWT signing keys.
- Access tokens.
- Refresh tokens.
- External identity associations.
- Financial records.
- Administrative privileges.
- Database credentials.

## Trust Boundaries

- Client to API.
- API to Google identity provider.
- Application to infrastructure.
- Infrastructure to PostgreSQL.
- Development environment to external services.

## Threat Assessment

| ID | Category | Threat | Risk | Proposed Mitigation |
|---|---|---|---|---|
| S01 | Spoofing | Credential theft | High | Identity password hashing and HTTPS |
| S02 | Spoofing | Forged Google identity | High | Provider token validation |
| S03 | Spoofing | Account linking abuse | High | Explicit verified account linking |
| S04 | Spoofing | Credential stuffing | High | Password blocklist, lockout and rate limiting |
| T01 | Tampering | Modified JWT | High | Signature and algorithm validation |
| T02 | Tampering | Refresh token replay | High | Rotation and reuse detection |
| T03 | Tampering | Concurrent token consumption | High | Atomic database operations |
| R01 | Repudiation | Denial of administrative actions | Medium | Security audit events |
| I01 | Disclosure | Database credential exposure | High | Secret management |
| I02 | Disclosure | Cross-user financial access | High | Resource ownership validation |
| I03 | Disclosure | Refresh token database exposure | High | Token hashing |
| I04 | Disclosure | Sensitive authentication logs | High | Log sanitization |
| I05 | Disclosure | Browser token theft | High | Secure token storage and XSS mitigation |
| D01 | Denial of Service | Automated login requests | High | Rate limiting |
| D02 | Denial of Service | Excessive request payloads | Medium | Request size limits |
| D03 | Denial of Service | Abusive account lockouts | Medium | Combined account and client rate limiting |
| E01 | Privilege Escalation | Self-assigned Admin role | High | Server-controlled role assignment |
| E02 | Privilege Escalation | Unauthorized admin endpoints | High | Authorization policies |
| E03 | Privilege Escalation | Revoked session remains usable | High | Server-side session validation |
| E04 | Privilege Escalation | Cross-user session revocation | High | Session ownership validation |
| E05 | Privilege Escalation | Cross-site request forgery | High | CSRF protection and cookie policies |

## Security Requirements

- Deny unauthorized requests by default.
- Apply the principle of least privilege.
- Validate all untrusted input.
- Never persist plaintext passwords or refresh tokens.
- Never expose secrets in logs or API responses.
- Use parameterized database operations.
- Prevent public administrative privilege assignment.
- Validate resource ownership independently of roles.
- Use established cryptographic libraries.
- Test security-sensitive concurrent operations.

## Residual Risks

The proposed controls do not eliminate every security risk.

Additional production requirements include:

- Mandatory email verification.
- Secure password recovery.
- Production secret management.
- Monitoring and incident response.
- Security event retention policies.
- Dependency vulnerability monitoring.
- Deployment security validation.
- Independent security assessment.

## Status

Updated during v0.3.0 development. Implemented controls have been validated through automated tests. Remaining controls require implementation and security review.


## Administrative Security Threats

| ID | Category | Threat | Risk | Mitigation |
|---|---|---|---|---|
| E06 | Privilege Escalation | Unverified administrator access | High | Current email confirmation requirement |
| E07 | Privilege Escalation | Unauthorized administrator provisioning | High | Controlled interactive CLI |
| T04 | Tampering | Concurrent account locking and authentication | High | User-level locking and transactions |
| T05 | Tampering | Partial administrative mutation | High | Transactional rollback |
| R02 | Repudiation | Rejected administrative requests without evidence | Medium | Independent security event persistence |
| D04 | Denial of Service | Administrative audit event flooding | High | Rate limiting and retention policies |
| D05 | Denial of Service | Administrative audit database failure | Medium | Bounded persistence attempt and error logging |
| I06 | Disclosure | Sensitive administrative response properties | High | Restricted response contracts |
| E08 | Privilege Escalation | Restoration of revoked sessions after unlocking | High | Permanent session revocation |

## Security Control Implementation Status

| Control | Status |
|---|---|
| Identity password hashing | Implemented |
| Password policy and initial blocklist | Implemented; expansion pending |
| Automatic account lockout | Implemented |
| Google identity validation | Implemented |
| Automatic email-based account linking prevention | Implemented |
| JWT signature and algorithm validation | Implemented |
| Refresh token hashing and rotation | Implemented |
| Refresh token reuse detection | Implemented |
| Server-side session validation | Implemented |
| Session ownership enforcement | Implemented |
| Role-based authorization | Implemented |
| Controlled administrator provisioning | Implemented |
| Administrator email confirmation enforcement | Implemented |
| Administrative account locking | Implemented |
| Transactional administrative auditing | Implemented |
| Rejected administrative request auditing | Implemented; best-effort |
| Authentication rate limiting | Pending |
| Administrative rate limiting | Pending |
| Comprehensive request size limits | Pending |
| Browser CSRF and CORS protection | Partial |
| Security event retention | Pending |
| Financial resource ownership enforcement | Pending financial API implementation |
| Production secret management | Pending deployment |
| Production email verification | Pending |
| Password recovery | Pending |

## Administrative Audit Residual Risks

Rejected request auditing is not guaranteed during database
outages or unexpected application failures.

Unmatched routes and rejected CLI operations are outside
the current administrative HTTP audit scope.

Audit event flooding requires rate limiting and retention
controls before production deployment.

Successful administrative audit records are transactional,
but database-level tamper resistance and external immutable
audit storage are not implemented.

## Development Security Validation

- 835 automated regression tests passed.
- Seven PostgreSQL migrations applied.
- Administrative authorization and account protection tested.
- Transaction rollback and concurrency scenarios tested.
- Successful and rejected administrative auditing tested.

These results do not constitute production security
certification or an independent security assessment.
