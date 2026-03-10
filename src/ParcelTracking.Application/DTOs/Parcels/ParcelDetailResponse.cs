namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelDetailResponse
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
    public string ServiceType { get; set; } = string.Empty;

    public decimal Weight { get; set; }
    public string WeightUnit { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public AddressResponse ShipperAddress { get; set; } = null!;
    public AddressResponse RecipientAddress { get; set; } = null!;

    public List<ContentItemResponse> ContentItems { get; set; } = new();

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }

    public int DaysInTransit { get; set; }
    public bool IsDelivered { get; set; }
}

public class ContentItemResponse
{
    public string HsCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitValue { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public string WeightUnit { get; set; } = string.Empty;
    public string CountryOfOrigin { get; set; } = string.Empty;
}

public class AddressResponse
{
    public int Id { get; set; }
    public string Street1 { get; set; } = string.Empty;
    public string? Street2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;

    public string? ContactName { get; set; }
    public string? Phone { get; set; }
}