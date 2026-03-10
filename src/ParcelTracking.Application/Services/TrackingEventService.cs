using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.Tracking;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class TrackingEventService : ITrackingEventService
{
    private readonly IParcelTrackingDbContext _db;

    public TrackingEventService(IParcelTrackingDbContext db)
    {
        _db = db;
    }

    public async Task<TrackingEventDto> CreateAsync(int parcelId, CreateTrackingEventRequest request)
    {
        var parcel = await _db.Parcels.FirstOrDefaultAsync(p => p.Id == parcelId);
        if (parcel is null)
            throw new KeyNotFoundException($"Parcel with ID {parcelId} not found.");
        var latestEvent = await _db.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefaultAsync();

        if (latestEvent is not null && request.Timestamp < latestEvent.Timestamp)
        {
            throw new InvalidOperationException(
                $"Event timestamp {request.Timestamp:O} is earlier than the most recent event at {latestEvent.Timestamp:O}. " +
                "Events must be in chronological order.");
        }
        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcelId,
            Timestamp = request.Timestamp,
            EventType = request.EventType,
            Description = request.Description,
            LocationCity = request.LocationCity,
            LocationState = request.LocationState,
            LocationCountry = request.LocationCountry,
            DelayReason = request.DelayReason
        };

        _db.TrackingEvents.Add(trackingEvent);

        parcel.Status = request.EventType switch
        {
            EventType.PickedUp => ParcelStatus.PickedUp,
            EventType.DepartedFacility => ParcelStatus.InTransit,
            EventType.ArrivedAtFacility => ParcelStatus.InTransit,
            EventType.InTransit => ParcelStatus.InTransit,
            EventType.OutForDelivery => ParcelStatus.OutForDelivery,
            EventType.DeliveryAttempted => ParcelStatus.OutForDelivery,
            EventType.Delivered => ParcelStatus.Delivered,
            EventType.Exception => ParcelStatus.Exception,
            EventType.Returned => ParcelStatus.Returned,
            _ => parcel.Status
        };

        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        return MapToDto(trackingEvent);
    }

    public async Task<List<TrackingEventDto>> GetByParcelIdAsync(
        int parcelId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null)
    {
        var parcelExists = await _db.Parcels
            .AnyAsync(p => p.Id == parcelId);

        if (!parcelExists)
            throw new KeyNotFoundException($"Parcel with ID {parcelId} not found.");

        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("'from' date must be earlier than or equal to 'to' date.");

        var query = _db.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(e => e.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.Timestamp <= to.Value);

        return await query
            .OrderBy(e => e.Timestamp)
            .Select(e => new TrackingEventDto
            {
                Id = e.Id,
                ParcelId = e.ParcelId,
                Timestamp = e.Timestamp,              
                EventType = e.EventType.ToString(),   
                Description = e.Description,
                LocationCity = e.LocationCity,
                LocationState = e.LocationState,
                LocationCountry = e.LocationCountry,
                DelayReason = e.DelayReason
            })
            .ToListAsync();
    }

    private static TrackingEventDto MapToDto(TrackingEvent e) => new()
    {
        Id = e.Id,
        ParcelId = e.ParcelId,
        Timestamp = e.Timestamp,
        EventType = e.EventType.ToString(),
        Description = e.Description,
        LocationCity = e.LocationCity,
        LocationState = e.LocationState,
        LocationCountry = e.LocationCountry,
        DelayReason = e.DelayReason
    };
}