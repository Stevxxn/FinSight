namespace FinSight.Domain.Enums;

public enum InvoiceStatus
{
    PendingProcessing = 1,
    Processing = 2,
    PendingReview = 3,
    Confirmed = 4,
    Rejected = 5,
    Failed = 6
}
