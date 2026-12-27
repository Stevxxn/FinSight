
# FinSight - Data Model

## Overview

FinSight uses a relational data model designed to manage personal
finances, financial accounts, transactions, budgets, transfers,
and invoices.

The persistence layer will use PostgreSQL and Entity Framework Core.

## Entity Relationship Diagram

```mermaid
erDiagram
    USER ||--o{ ACCOUNT : owns
    USER ||--o{ CATEGORY : owns
    USER ||--o{ INVOICE : uploads
    ACCOUNT ||--o{ TRANSACTION : contains
    ACCOUNT ||--o{ TRANSFER : sends
    ACCOUNT ||--o{ TRANSFER : receives
    CATEGORY o|--o{ TRANSACTION : classifies
    CATEGORY ||--o{ BUDGET : defines
    TRANSFER o|--|{ TRANSACTION : generates
    TRANSACTION o|--o| INVOICE : references
    INVOICE ||--o{ INVOICE_ITEM : contains
```

## Core Entities

| Entity | Responsibility |
|---|---|
| User | User identity and data ownership |
| Account | Cash, bank and savings accounts |
| Category | Income and expense classification |
| Transaction | Individual financial movements |
| Transfer | Internal movements between accounts |
| Budget | Monthly spending limits |
| Invoice | Uploaded financial documents |
| InvoiceItem | Individual invoice line items |

## Business Rules

- All entities use UUID identifiers.
- Monetary values use decimal precision.
- USD is the initial supported currency.
- Account balances may be negative.
- Account balances are calculated from financial movements.
- Transaction amounts must be greater than zero.
- Users can only access their own financial data.
- Default categories can be provisioned for each user.
- Users can create custom categories.
- Income and expense transactions require a matching category.
- Transfer transactions do not require a category.
- Transfers must occur between different accounts of the same user.
- Each transfer generates exactly two linked transactions.
- Both transfer transactions must be persisted atomically.
- Transfers do not count as income or expenses.
- Monthly budgets apply to expense categories.
- Only one budget per category and month is allowed.
- Invoices may exist without a linked transaction during review.
- Confirmed invoices must be checked for duplicates.
- Extracted invoice data requires user confirmation.
- Audit timestamps are stored in UTC.

## Account Types

- Cash
- Bank
- Savings

## Transaction Types

- Income
- Expense
- TransferIn
- TransferOut

## Category Types

- Income
- Expense

## Invoice Processing

Supported document formats:

- XML
- PDF
- JPG
- PNG

XML documents are parsed directly.
Images and scanned documents are processed using OCR.

Invoice line items include product descriptions, quantities,
unit prices, discounts, and taxes.

## Security Considerations

- User-level data isolation.
- No storage of banking credentials.
- No direct banking integration in the initial release.
- Uploaded documents must be validated.
- Sensitive configuration must remain outside source control.
- Financial data must not be written to application logs.

## Future Extensions

- Credit cards.
- Digital wallets.
- Multiple currencies.
- Recurring transactions.
- Financial goals.
- AI-powered financial insights.
