namespace ParcelTracking.Application.DTOs.DeliveryEstimates;

public class DeliveryEstimateResult
{
    public DateOnly EarliestDelivery { get; init; }
    public DateOnly LatestDelivery { get; init; }
    public DeliveryConfidenceLevel Confidence { get; init; }
}

public enum DeliveryConfidenceLevel
{
    Low,
    Medium,
    High
}