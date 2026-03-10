using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.DeliveryEstimates;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class DeliveryEstimationService : IDeliveryEstimationService
{
    private static readonly Dictionary<ServiceType, TransitTimeRange> DomesticTransitTimes = new()
    {
        [ServiceType.Economy] = new TransitTimeRange(5, 7),
        [ServiceType.Standard] = new TransitTimeRange(3, 5),
        [ServiceType.Express] = new TransitTimeRange(1, 2),
        [ServiceType.Overnight] = new TransitTimeRange(1, 1)
    };

    private const int InternationalMinAdditionalDays = 3;
    private const int InternationalMaxAdditionalDays = 5;

    public DeliveryEstimateResult Calculate(Parcel parcel)
    {
        EnsureAddressesLoaded(parcel);

        var isInternational = IsInternational(parcel);
        var transitRange = GetTransitTimeRange(parcel.ServiceType, isInternational);
        var startDate = DateOnly.FromDateTime(parcel.CreatedAt.UtcDateTime);

        return new DeliveryEstimateResult
        {
            EarliestDelivery = AddBusinessDays(startDate, transitRange.MinDays),
            LatestDelivery = AddBusinessDays(startDate, transitRange.MaxDays),
            Confidence = DetermineConfidence(parcel.Status)
        };
    }

    public DeliveryEstimateResult Recalculate(Parcel parcel, DateOnly fromDate)
    {
        EnsureAddressesLoaded(parcel);

        var isInternational = IsInternational(parcel);
        var transitRange = GetTransitTimeRange(parcel.ServiceType, isInternational);

        var createdDate = DateOnly.FromDateTime(parcel.CreatedAt.UtcDateTime);
        var elapsed = CountBusinessDays(createdDate, fromDate);

        var remainingMin = Math.Max(1, transitRange.MinDays - elapsed);
        var remainingMax = Math.Max(1, transitRange.MaxDays - elapsed);

        return new DeliveryEstimateResult
        {
            EarliestDelivery = AddBusinessDays(fromDate, remainingMin),
            LatestDelivery = AddBusinessDays(fromDate, remainingMax),
            Confidence = DetermineConfidence(parcel.Status)
        };
    }

    private static void EnsureAddressesLoaded(Parcel parcel)
    {
        if (parcel.ShipperAddress is null || parcel.RecipientAddress is null)
            throw new InvalidOperationException(
                "Parcel must have ShipperAddress and RecipientAddress loaded (Include them before calling estimation).");
    }

    private static bool IsInternational(Parcel parcel) =>
        !string.Equals(
            parcel.ShipperAddress!.CountryCode,
            parcel.RecipientAddress!.CountryCode,
            StringComparison.OrdinalIgnoreCase);

    private static TransitTimeRange GetTransitTimeRange(ServiceType serviceType, bool isInternational)
    {
        var baseRange = DomesticTransitTimes[serviceType];

        if (!isInternational)
            return baseRange;

        return new TransitTimeRange(
            baseRange.MinDays + InternationalMinAdditionalDays,
            baseRange.MaxDays + InternationalMaxAdditionalDays);
    }

    private static DeliveryConfidenceLevel DetermineConfidence(ParcelStatus status) =>
        status switch
        {
            ParcelStatus.OutForDelivery => DeliveryConfidenceLevel.High,
            ParcelStatus.Delivered => DeliveryConfidenceLevel.High,
            ParcelStatus.InTransit => DeliveryConfidenceLevel.Medium,
            _ => DeliveryConfidenceLevel.Low
        };
    private static DateOnly AddBusinessDays(DateOnly startDate, int businessDays)
    {
        var current = startDate;
        var added = 0;

        while (added < businessDays)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
            {
                added++;
            }
        }

        return current;
    }

    private static int CountBusinessDays(DateOnly from, DateOnly to)
    {
        var count = 0;
        var current = from;

        while (current < to)
        {
            current = current.AddDays(1);

            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
            {
                count++;
            }
        }

        return count;
    }
}