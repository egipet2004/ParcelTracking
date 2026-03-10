using Microsoft.EntityFrameworkCore;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Abstractions;

public interface IParcelTrackingDbContext
{
    DbSet<Address> Addresses { get; }
    DbSet<Parcel> Parcels { get; }
    DbSet<TrackingEvent> TrackingEvents {get;}
    DbSet<ParcelContentItem> ParcelContentItems {get;}
    DbSet<DeliveryConfirmation> DeliveryConfirmations { get;}
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}