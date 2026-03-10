namespace ParcelTracking.Domain.Entities;
using System.ComponentModel.DataAnnotations;

public class ParcelWatcher
{
    public int Id { get; set; }

    [Required]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<Parcel> Parcels { get; set; } = new List<Parcel>();
}