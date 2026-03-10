using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Utilities;

public static class ParcelSearchParamsValidator
{
    public static void Validate(ParcelSearchParams searchParams)
    {
        searchParams.PageSize = Math.Clamp(searchParams.PageSize, 1, 100);

        if (searchParams.CreatedFrom.HasValue &&
            searchParams.CreatedTo.HasValue &&
            searchParams.CreatedFrom > searchParams.CreatedTo)
        {
            throw new InvalidOperationException("CreatedFrom must be before CreatedTo");
        }
    }
}