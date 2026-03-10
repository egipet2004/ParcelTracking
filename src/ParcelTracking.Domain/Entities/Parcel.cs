namespace ParcelTracking.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using ParcelTracking.Domain.Enums;

public class Parcel
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string TrackingNumber { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public ServiceType ServiceType { get; set; }
    public ParcelStatus Status { get; set; }
    public int ShipperAddressId { get; set; }
    public Address ShipperAddress { get; set; } = null!;

    public int RecipientAddressId { get; set; }
    public Address RecipientAddress { get; set; } = null!;
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public decimal Length { get; set; }
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public DimensionUnit DimensionUnit { get; set; }
    public decimal DeclaredValue { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "USD";
    public DateTimeOffset? EstimatedDeliveryDate { get; set; }
    public DateTimeOffset? ActualDeliveryDate { get; set; }
    public int DeliveryAttempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<TrackingEvent> TrackingEvents { get; set; } = new List<TrackingEvent>();
    public ICollection<ParcelContentItem> ContentItems { get; set; } = new List<ParcelContentItem>();
    public DeliveryConfirmation? DeliveryConfirmation { get; set; }
    public ICollection<ParcelWatcher> Watchers { get; set; } = new List<ParcelWatcher>();
}