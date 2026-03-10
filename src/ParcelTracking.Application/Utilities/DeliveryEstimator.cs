using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Utilities;

public static class DeliveryEstimator
{
    private static readonly Dictionary<ServiceType, int> TransitDaysByEnum = new()
    {
        [ServiceType.Standard] = 7,
        [ServiceType.Express] = 3,
        [ServiceType.Overnight] = 1,
        [ServiceType.Economy] = 10
    };
    private static readonly Dictionary<string, int> TransitDaysByString =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Standard"] = 7,
            ["Express"] = 3,
            ["Overnight"] = 1,
            ["Economy"] = 10
        };
    public static DateTimeOffset EstimateDeliveryDate(ServiceType serviceType, DateTimeOffset registrationDate)
    {
        var days = TransitDaysByEnum.TryGetValue(serviceType, out var d) ? d : 7;
        return AddBusinessDays(registrationDate, days);
    }
    public static DateTimeOffset EstimateDeliveryDate(string serviceType, DateTimeOffset registrationDate)
    {
        var days = TransitDaysByString.TryGetValue(serviceType, out var d) ? d : 7;
        return AddBusinessDays(registrationDate, days);
    }
    public static DateTimeOffset EstimateDeliveryDate(DateTimeOffset registrationDate, int businessDays)
        => AddBusinessDays(registrationDate, businessDays);

    private static DateTimeOffset AddBusinessDays(DateTimeOffset start, int days)
    {
        var current = start;
        var added = 0;

        while (added < days)
        {
            current = current.AddDays(1);

            if (current.DayOfWeek != DayOfWeek.Saturday &&
                current.DayOfWeek != DayOfWeek.Sunday)
            {
                added++;
            }
        }

        return current;
    }
}