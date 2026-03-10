namespace ParcelTracking.Application.DTOs.DeliveryEstimates;

public class EstimatedDeliveryDto
{
    public DateOnly EarliestDelivery { get; init; }
    public DateOnly LatestDelivery { get; init; }
    public string Confidence { get; init; } = string.Empty;
    public string ServiceType { get; init; } = string.Empty;
    public bool IsInternational { get; init; }
}