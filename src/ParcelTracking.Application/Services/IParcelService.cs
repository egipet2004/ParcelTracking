using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.Tracking;
using Microsoft.AspNetCore.JsonPatch;
using ParcelTracking.Application.Results;
using ParcelTracking.Application.DTOs.DeliveryEstimates;

namespace ParcelTracking.Application.Services;

public interface IParcelService
{
    Task<ParcelResponse> RegisterAsync(RegisterParcelRequest request);

    Task<ParcelDetailResponse> GetByIdAsync(int id);

    Task<TrackingResponse> GetByTrackingNumberAsync(string trackingNumber);

    Task<ParcelDetailResponse?> UpdateStatusAsync(int id, JsonPatchDocument<ParcelPatchModel> patchDoc);

    Task<PagedResult<ParcelListItemResponse>> SearchParcelsAsync(ParcelSearchParams searchParams);

    Task<EstimatedDeliveryDto?> CalculateEstimatedDeliveryAsync(int parcelId);
    
    Task<EstimatedDeliveryDto?> RecalculateEstimatedDeliveryAsync(int parcelId);
}