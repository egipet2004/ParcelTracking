namespace ParcelTracking.Application.DTOs.Tracking;

public class TrackingResponse
{
    public string TrackingNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    public string RecipientCity { get; set; } = string.Empty;
    public string RecipientState { get; set; } = string.Empty;

    public decimal Weight { get; set; }

    public DateTimeOffset ShippedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }

    public int DaysInTransit { get; set; }
    public bool IsDelivered { get; set; }

    public List<TrackingEventResponse> TrackingEvents { get; set; } = new();
}

public class TrackingEventResponse
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }

    public string? LocationCity { get; set; }
    public string? LocationState { get; set; }
    public string? LocationCountry { get; set; }
}