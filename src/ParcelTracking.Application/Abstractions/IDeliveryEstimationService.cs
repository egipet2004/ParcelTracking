using ParcelTracking.Application.DTOs.DeliveryEstimates;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Abstractions;

public interface IDeliveryEstimationService
{
    DeliveryEstimateResult Calculate(Parcel parcel);
    DeliveryEstimateResult Recalculate(Parcel parcel, DateOnly fromDate);
}