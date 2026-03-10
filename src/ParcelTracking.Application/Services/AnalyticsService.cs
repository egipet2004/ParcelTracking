using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly IParcelTrackingDbContext _db;

    public AnalyticsService(IParcelTrackingDbContext db)
    {
        _db = db;
    }

    public async Task<List<ParcelCountByStatusDto>> GetParcelCountByStatusAsync()
    {
        var counts = await _db.Parcels
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var allStatuses = Enum.GetValues<ParcelStatus>();

        return allStatuses
            .Select(status => new ParcelCountByStatusDto
            {
                Status = status.ToString(),
                Count = counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0
            })
            .OrderByDescending(x => x.Count)
            .ToList();
    }

    public async Task<DeliveryPerformanceDto> GetDeliveryPerformanceAsync(
        DateTimeOffset from,
        DateTimeOffset to)
    {
        var query = _db.Parcels
            .Where(p => p.CreatedAt >= from && p.CreatedAt <= to);

        var totalParcels = await query.CountAsync();

        var statusCounts = await query
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var delivered = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Delivered)?.Count ?? 0;

        var inTransit = statusCounts
            .Where(s =>
                s.Status == ParcelStatus.InTransit ||
                s.Status == ParcelStatus.OutForDelivery ||
                s.Status == ParcelStatus.PickedUp)
            .Sum(s => s.Count);

        var exceptions = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Exception)?.Count ?? 0;

        double averageDeliveryTimeHours = 0;

        var deliveredDurations = await query
            .Where(p => p.Status == ParcelStatus.Delivered && p.ActualDeliveryDate != null)
            .Select(p => new
            {
                p.CreatedAt,
                ActualDeliveryDate = p.ActualDeliveryDate!.Value
            })
            .ToListAsync();

        if (deliveredDurations.Count > 0)
        {
            averageDeliveryTimeHours = Math.Round(
                deliveredDurations.Average(x =>
                    (x.ActualDeliveryDate - x.CreatedAt).TotalHours),
                1);
        }

        double onTimePercentage = 0;

        if (delivered > 0)
        {
            var onTimeCount = await query.CountAsync(p =>
                p.Status == ParcelStatus.Delivered &&
                p.ActualDeliveryDate != null &&
                p.EstimatedDeliveryDate != null &&
                p.ActualDeliveryDate <= p.EstimatedDeliveryDate);

            onTimePercentage = Math.Round((double)onTimeCount / delivered * 100, 1);
        }

        return new DeliveryPerformanceDto
        {
            From = from,
            To = to,
            TotalParcels = totalParcels,
            Delivered = delivered,
            InTransit = inTransit,
            Exceptions = exceptions,
            AverageDeliveryTimeHours = averageDeliveryTimeHours,
            OnTimePercentage = onTimePercentage
        };
    }
}