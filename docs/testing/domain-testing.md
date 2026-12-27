
# Domain Testing

## Overview

FinSight uses xUnit to validate its domain entities,
value objects, and financial business rules.

The domain test suite is independent of databases,
external services, and infrastructure dependencies.

## Test Stack

| Technology | Version |
|---|---|
| .NET SDK | 10.0.405 |
| xUnit | 2.9.3 |
| xUnit Visual Studio Runner | 3.1.4 |
| Microsoft.NET.Test.Sdk | 17.14.1 |
| Coverlet Collector | 6.0.4 |

## Baseline Results

Version: v0.2.0 development

Date: 2026-12-26

| Metric | Result |
|---|---:|
| Total tests | 166 |
| Passed | 166 |
| Failed | 0 |
| Skipped | 0 |
| Test pass rate | 100% |
| Line coverage | 89.92% |
| Branch coverage | 89.44% |
| Covered lines | 678 |
| Executable lines | 754 |

## Coverage by Class

| Class | Line Coverage | Branch Coverage |
|---|---:|---:|
| Account | 95.08% | 100% |
| Budget | 93.33% | 100% |
| Category | 87.93% | 83.33% |
| Transaction | 85.95% | 87.80% |
| Transfer | 88.46% | 90% |
| Invoice | 90.27% | 87.09% |
| InvoiceItem | 90.69% | 95% |
| Money | 84.61% | 83.33% |
| MonthlyPeriod | 100% | 92.85% |
| BaseEntity | 100% | 100% |
| AuditableEntity | 100% | 100% |
| DomainException | 100% | 100% |

## Validated Business Rules

- Account creation and lifecycle management.
- Negative account balances.
- Category ownership and transaction compatibility.
- Positive transaction and transfer amounts.
- Monetary precision and supported amount limits.
- Transfer balance conservation.
- Monthly budget validation.
- Calendar boundaries and leap years.
- Invoice processing and review workflow.
- Invoice item calculations.
- Invoice confirmation and transaction association.
- Protection against invalid invoice modifications.
- Preservation of invoice state after rejected amounts.

## Running Tests

From the repository root:

```bash
dotnet test FinSight.slnx
```

## Collecting Coverage

```bash
dotnet test tests/unit/FinSight.Domain.Tests/FinSight.Domain.Tests.csproj --collect:"XPlat Code Coverage" --results-directory TestResults/coverage
```

Coverage reports are generated in Cobertura XML format.

Generated test results are excluded from version control.

## Quality Targets

- Test pass rate: 100%.
- Line coverage: at least 90%.
- Branch coverage: at least 85%.

The current baseline meets the test pass rate and
branch coverage targets. Line coverage remains
slightly below the proposed target.

## Current Limitations

Domain tests do not yet validate:

- Database constraints.
- Persistence and transaction atomicity.
- Concurrent operations.
- Authentication and authorization.
- Duplicate invoice detection.
- Ecuadorian electronic invoice compliance.
- OCR accuracy.
- API and frontend integration.

These areas will be addressed in subsequent
development stages.

Coverage percentages represent executed code and
do not guarantee the absence of defects.
