namespace ParcelTracking.Domain.Entities;
using System.ComponentModel.DataAnnotations;

public class DeliveryConfirmation
{
    public int Id { get; set; }

    public int ParcelId { get; set; }
    public Parcel Parcel { get; set; } = null!;

    [MaxLength(200)]
    public string? ReceivedBy { get; set; } = string.Empty;

    [MaxLength(200)]
    public string DeliveryLocation { get; set; } = string.Empty;

    public string? SignatureImage { get; set; }

    public DateTimeOffset DeliveredAt { get; set; }

    public DateTimeOffset CreatedAt {get; set; }
}