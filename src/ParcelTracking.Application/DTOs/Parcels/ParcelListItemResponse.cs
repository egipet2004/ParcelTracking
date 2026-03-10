namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelListItemResponse
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = default!;
    public string Status { get; set; } = default!;
    public string ServiceType { get; set; } = default!;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EstimatedDeliveryDate { get; set; }
}