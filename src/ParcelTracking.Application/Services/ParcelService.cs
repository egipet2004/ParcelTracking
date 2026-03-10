using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.DeliveryEstimates;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.Tracking;
using ParcelTracking.Application.Exceptions;
using ParcelTracking.Application.Results;
using ParcelTracking.Application.Utilities;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Rules;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.JsonPatch.Exceptions;

namespace ParcelTracking.Application.Services;

public class ParcelService : IParcelService
{
    private readonly IParcelTrackingDbContext _db;
    private readonly ILogger<ParcelService> _logger;
    private readonly IDeliveryEstimationService _estimationService;

    public ParcelService(
        IParcelTrackingDbContext db,
        ILogger<ParcelService> logger,
        IDeliveryEstimationService estimationService)
    {
        _db = db;
        _logger = logger;
        _estimationService = estimationService;
    }

    public async Task<ParcelResponse> RegisterAsync(RegisterParcelRequest request)
    {
        var shipper = await _db.Addresses.FindAsync(request.ShipperAddressId);
        if (shipper is null)
            throw new InvalidOperationException($"Shipper address {request.ShipperAddressId} not found.");

        var recipient = await _db.Addresses.FindAsync(request.RecipientAddressId);
        if (recipient is null)
            throw new InvalidOperationException($"Recipient address {request.RecipientAddressId} not found.");

        if (!Enum.TryParse<ServiceType>(request.ServiceType, ignoreCase: true, out var serviceType))
            throw new InvalidOperationException($"Unsupported service type '{request.ServiceType}'.");

        string trackingNumber;
        do
        {
            trackingNumber = TrackingNumberGenerator.Generate();
        }
        while (await _db.Parcels.AnyAsync(p => p.TrackingNumber == trackingNumber));

        var now = DateTimeOffset.UtcNow;
        var eta = DeliveryEstimator.EstimateDeliveryDate(serviceType, now);

        if (!Enum.TryParse<WeightUnit>(request.Weight.Unit, ignoreCase: true, out var weightUnit))
            throw new InvalidOperationException($"Unsupported weight unit '{request.Weight.Unit}'.");

        if (!Enum.TryParse<DimensionUnit>(request.Dimensions.Unit, ignoreCase: true, out var dimUnit))
            throw new InvalidOperationException($"Unsupported dimension unit '{request.Dimensions.Unit}'.");

        var parcel = new Parcel
        {
            TrackingNumber = trackingNumber,
            Description = request.Description,
            ServiceType = serviceType,
            Status = ParcelStatus.LabelCreated,

            ShipperAddressId = request.ShipperAddressId,
            RecipientAddressId = request.RecipientAddressId,

            Weight = request.Weight.Value,
            WeightUnit = weightUnit,
            Length = request.Dimensions.Length,
            Width = request.Dimensions.Width,
            Height = request.Dimensions.Height,
            DimensionUnit = dimUnit,

            DeclaredValue = request.DeclaredValue.Amount,
            Currency = request.DeclaredValue.Currency,

            EstimatedDeliveryDate = eta,
            CreatedAt = now,
            UpdatedAt = now,

            ContentItems = request.ContentItems.Select(ci => new ParcelContentItem
            {
                HsCode = ci.HsCode,
                Description = ci.Description,
                Quantity = ci.Quantity,
                UnitValue = ci.UnitValue,
                Currency = ci.Currency,
                Weight = ci.Weight,
                WeightUnit = Enum.TryParse<WeightUnit>(ci.WeightUnit, true, out var ciWu) ? ciWu : weightUnit,
                CountryOfOrigin = ci.CountryOfOrigin
            }).ToList()
        };

        var evt = new TrackingEvent
        {
            Parcel = parcel,
            Timestamp = now,
            EventType = EventType.LabelCreated,
            Description = "Label created, shipment information sent to carrier",
            LocationCity = shipper.City,
            LocationState = shipper.State,
            LocationCountry = shipper.CountryCode
        };

        _db.Parcels.Add(parcel);
        _db.TrackingEvents.Add(evt);

        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Registered parcel {TrackingNumber} ({ParcelId})",
            parcel.TrackingNumber,
            parcel.Id);

        return MapToResponse(parcel);
    }

    public async Task<ParcelDetailResponse?> GetByIdAsync(int id)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
            throw new ParcelNotFoundException(id);

        return MapToDetailResponse(parcel);
    }

    public async Task<TrackingResponse?> GetByTrackingNumberAsync(string trackingNumber)
    {
        var parcel = await _db.Parcels
            .Include(p => p.RecipientAddress)
            .Include(p => p.TrackingEvents)
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
            throw new ParcelNotFoundException(trackingNumber);

        return MapToTrackingResponse(parcel);
    }

    public async Task<ParcelDetailResponse?> UpdateStatusAsync(
    int id,
    JsonPatchDocument<ParcelPatchModel> patchDoc)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
            return null;

        if (ParcelStatusRules.IsTerminal(parcel.Status))
            throw new ParcelInTerminalStateException(parcel.Id, parcel.Status);

        var patchModel = new ParcelPatchModel
        {
            Status = parcel.Status.ToString()
        };

        try
        {
            patchDoc.ApplyTo(patchModel);
        }
        catch (JsonPatchException ex)
        {
            throw new InvalidOperationException(
                $"Invalid patch document: {ex.Message}", ex);
        }

        if (string.IsNullOrWhiteSpace(patchModel.Status))
            return MapToDetailResponse(parcel);

        if (!Enum.TryParse<ParcelStatus>(
                patchModel.Status,
                ignoreCase: true,
                out var requestedStatus))
        {
            throw new InvalidOperationException(
                $"Unknown status '{patchModel.Status}'.");
        }

        var originalStatus = parcel.Status;

        if (requestedStatus != originalStatus)
        {
            // Delivered нельзя выставлять через PATCH.
            // Delivered должен ставиться только через delivery confirmation endpoint.
            if (requestedStatus == ParcelStatus.Delivered)
            {
                throw new InvalidOperationException(
                    "Status 'Delivered' cannot be set via PATCH. " +
                    "Use the delivery confirmation endpoint instead.");
            }

            if (!ParcelStatusRules.CanTransition(originalStatus, requestedStatus))
            {
                var allowed = ParcelStatusRules.GetAllowedTransitions(originalStatus);
                throw new InvalidStatusTransitionException(
                    originalStatus,
                    requestedStatus,
                    allowed);
            }

            parcel.Status = requestedStatus;
        }

        parcel.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        return MapToDetailResponse(parcel);
    }

    public async Task<PagedResult<ParcelListItemResponse>> SearchParcelsAsync(ParcelSearchParams searchParams)
    {
        ParcelSearchParamsValidator.Validate(searchParams);

        IQueryable<Parcel> query = _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress);

        if (searchParams.Status.HasValue)
            query = query.Where(p => p.Status == searchParams.Status.Value);

        if (searchParams.ServiceType.HasValue)
            query = query.Where(p => p.ServiceType == searchParams.ServiceType.Value);

        if (searchParams.CreatedFrom.HasValue)
            query = query.Where(p => p.CreatedAt >= searchParams.CreatedFrom.Value);

        if (searchParams.CreatedTo.HasValue)
            query = query.Where(p => p.CreatedAt <= searchParams.CreatedTo.Value);

        if (!string.IsNullOrWhiteSpace(searchParams.City))
        {
            var city = searchParams.City.Trim();
            query = query.Where(p =>
                p.ShipperAddress.City == city ||
                p.RecipientAddress.City == city);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.Country))
        {
            var country = searchParams.Country.Trim();
            query = query.Where(p =>
                p.ShipperAddress.CountryCode == country ||
                p.RecipientAddress.CountryCode == country);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.Keyword))
        {
            var keyword = searchParams.Keyword.Trim().ToLower();
            query = query.Where(p =>
                p.TrackingNumber.ToLower().Contains(keyword) ||
                (p.Description ?? "").ToLower().Contains(keyword));
        }

        var totalCount = await query.CountAsync();

        var sortBy = (searchParams.SortBy ?? "createdAt").Trim().ToLowerInvariant();

        query = (sortBy, searchParams.SortDescending) switch
        {
            ("createdat", true) => query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id),
            ("createdat", false) => query.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id),

            ("estimateddeliverydate", true) => query
                .OrderByDescending(p => p.EstimatedDeliveryDate)
                .ThenByDescending(p => p.Id),

            ("estimateddeliverydate", false) => query
                .OrderBy(p => p.EstimatedDeliveryDate)
                .ThenBy(p => p.Id),

            ("status", true) => query.OrderByDescending(p => p.Status).ThenByDescending(p => p.Id),
            ("status", false) => query.OrderBy(p => p.Status).ThenBy(p => p.Id),

            _ => query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
        };

        query = ApplyCursor(query, searchParams, sortBy);

        var entities = await query
            .Take(searchParams.PageSize + 1)
            .ToListAsync();

        var hasNextPage = entities.Count > searchParams.PageSize;
        var pageEntities = entities.Take(searchParams.PageSize).ToList();

        var items = pageEntities.Select(p => new ParcelListItemResponse
        {
            Id = p.Id,
            TrackingNumber = p.TrackingNumber,
            Status = p.Status.ToString(),
            ServiceType = p.ServiceType.ToString(),
            Description = p.Description ?? string.Empty,
            CreatedAt = p.CreatedAt,
            EstimatedDeliveryDate = p.EstimatedDeliveryDate
        }).ToList();

        string? nextCursor = null;
        if (hasNextPage && pageEntities.Count > 0)
        {
            var last = pageEntities[^1];
            nextCursor = BuildNextCursor(last, sortBy);
        }

        return new PagedResult<ParcelListItemResponse>
        {
            Items = items,
            TotalCount = totalCount,
            PageSize = searchParams.PageSize,
            Cursor = searchParams.Cursor,
            NextCursor = nextCursor,
            HasNextPage = hasNextPage
        };
    }

    public async Task<EstimatedDeliveryDto?> CalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            return null;

        var estimate = _estimationService.Calculate(parcel);

        var isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            Confidence = estimate.Confidence.ToString(),
            ServiceType = parcel.ServiceType.ToString(),
            IsInternational = isInternational
        };
    }

    public async Task<EstimatedDeliveryDto?> RecalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.TrackingEvents)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            return null;

        var latestEvent = parcel.TrackingEvents
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefault();

        var fromDate = latestEvent is not null
            ? DateOnly.FromDateTime(latestEvent.Timestamp.UtcDateTime)
            : DateOnly.FromDateTime(DateTime.UtcNow);

        var estimate = _estimationService.Recalculate(parcel, fromDate);

        parcel.EstimatedDeliveryDate = new DateTimeOffset(
            estimate.LatestDelivery.ToDateTime(TimeOnly.MinValue),
            TimeSpan.Zero);

        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        var isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            Confidence = estimate.Confidence.ToString(),
            ServiceType = parcel.ServiceType.ToString(),
            IsInternational = isInternational
        };
    }

    private static IQueryable<Parcel> ApplyCursor(IQueryable<Parcel> query, ParcelSearchParams p, string sortBy)
    {
        if (string.IsNullOrWhiteSpace(p.Cursor))
            return query;

        if (!CursorHelper.TryDecode(p.Cursor, out var cursorSortField, out var cursorSortValue, out var lastId))
            return query;

        if (!string.Equals(cursorSortField, sortBy, StringComparison.OrdinalIgnoreCase))
            return query;

        var desc = p.SortDescending;

        return sortBy switch
        {
            "createdat" => ApplyCursorForCreatedAt(query, cursorSortValue, lastId, desc),
            "estimateddeliverydate" => ApplyCursorForEstimatedDeliveryDate(query, cursorSortValue, lastId, desc),
            "status" => ApplyCursorForStatus(query, cursorSortValue, lastId, desc),
            _ => query
        };
    }

    private static IQueryable<Parcel> ApplyCursorForCreatedAt(
        IQueryable<Parcel> query, string sortValue, int lastId, bool desc)
    {
        if (!CursorHelper.TryParseRoundtrip(sortValue, out var lastCreatedAt))
            return query;

        if (desc)
        {
            return query.Where(p =>
                p.CreatedAt < lastCreatedAt ||
                (p.CreatedAt == lastCreatedAt && p.Id < lastId));
        }

        return query.Where(p =>
            p.CreatedAt > lastCreatedAt ||
            (p.CreatedAt == lastCreatedAt && p.Id > lastId));
    }

    private static IQueryable<Parcel> ApplyCursorForEstimatedDeliveryDate(
        IQueryable<Parcel> query, string sortValue, int lastId, bool desc)
    {
        DateTimeOffset? lastEta = null;

        if (!string.Equals(sortValue, "null", StringComparison.OrdinalIgnoreCase))
        {
            if (!CursorHelper.TryParseRoundtrip(sortValue, out var parsed))
                return query;

            lastEta = parsed;
        }

        if (desc)
        {
            return query.Where(p =>
                p.EstimatedDeliveryDate < lastEta ||
                (p.EstimatedDeliveryDate == lastEta && p.Id < lastId));
        }

        return query.Where(p =>
            p.EstimatedDeliveryDate > lastEta ||
            (p.EstimatedDeliveryDate == lastEta && p.Id > lastId));
    }

    private static IQueryable<Parcel> ApplyCursorForStatus(
        IQueryable<Parcel> query, string sortValue, int lastId, bool desc)
    {
        if (!int.TryParse(sortValue, out var statusInt))
            return query;

        var lastStatus = (ParcelStatus)statusInt;

        if (desc)
        {
            return query.Where(p =>
                p.Status < lastStatus ||
                (p.Status == lastStatus && p.Id < lastId));
        }

        return query.Where(p =>
            p.Status > lastStatus ||
            (p.Status == lastStatus && p.Id > lastId));
    }

    private static string BuildNextCursor(Parcel last, string sortBy)
    {
        return sortBy switch
        {
            "createdat" => CursorHelper.Encode(
                "createdat",
                CursorHelper.ToRoundtrip(last.CreatedAt),
                last.Id),

            "estimateddeliverydate" => CursorHelper.Encode(
                "estimateddeliverydate",
                last.EstimatedDeliveryDate.HasValue
                    ? CursorHelper.ToRoundtrip(last.EstimatedDeliveryDate.Value)
                    : "null",
                last.Id),

            "status" => CursorHelper.Encode(
                "status",
                ((int)last.Status).ToString(),
                last.Id),

            _ => CursorHelper.Encode(
                "createdat",
                CursorHelper.ToRoundtrip(last.CreatedAt),
                last.Id)
        };
    }

    private static ParcelResponse MapToResponse(Parcel p) => new()
    {
        Id = p.Id,
        TrackingNumber = p.TrackingNumber,
        ShipperAddressId = p.ShipperAddressId,
        RecipientAddressId = p.RecipientAddressId,
        ServiceType = p.ServiceType.ToString(),
        Status = p.Status.ToString(),
        Description = p.Description ?? string.Empty,

        Weight = new WeightDto
        {
            Value = p.Weight,
            Unit = p.WeightUnit.ToString()
        },

        Dimensions = new DimensionsDto
        {
            Length = p.Length,
            Width = p.Width,
            Height = p.Height,
            Unit = p.DimensionUnit.ToString()
        },

        DeclaredValue = new DeclaredValueDto
        {
            Amount = p.DeclaredValue,
            Currency = p.Currency
        },

        ContentItems = p.ContentItems.Select(ci => new ContentItemDto
        {
            HsCode = ci.HsCode,
            Description = ci.Description,
            Quantity = ci.Quantity,
            UnitValue = ci.UnitValue,
            Currency = ci.Currency,
            Weight = ci.Weight,
            WeightUnit = ci.WeightUnit.ToString(),
            CountryOfOrigin = ci.CountryOfOrigin
        }).ToList(),

        EstimatedDeliveryDate = p.EstimatedDeliveryDate,
        CreatedAt = p.CreatedAt
    };

    private static ParcelDetailResponse MapToDetailResponse(Parcel p)
    {
        var deliveredAt = p.ActualDeliveryDate;

        return new ParcelDetailResponse
        {
            Id = p.Id,
            TrackingNumber = p.TrackingNumber,
            Status = p.Status.ToString(),
            ServiceType = p.ServiceType.ToString(),
            Weight = p.Weight,
            WeightUnit = p.WeightUnit.ToString(),
            Description = p.Description ?? string.Empty,

            ShipperAddress = MapToAddressResponse(p.ShipperAddress),
            RecipientAddress = MapToAddressResponse(p.RecipientAddress),

            ContentItems = p.ContentItems.Select(ci => new ContentItemResponse
            {
                HsCode = ci.HsCode,
                Description = ci.Description,
                Quantity = ci.Quantity,
                UnitValue = ci.UnitValue,
                Currency = ci.Currency,
                Weight = ci.Weight,
                WeightUnit = ci.WeightUnit.ToString(),
                CountryOfOrigin = ci.CountryOfOrigin
            }).ToList(),

            CreatedAt = p.CreatedAt.UtcDateTime,
            DeliveredAt = deliveredAt?.UtcDateTime,
            DaysInTransit = CalculateDaysInTransit(p.CreatedAt, deliveredAt),
            IsDelivered = p.Status == ParcelStatus.Delivered
        };
    }

    private static TrackingResponse MapToTrackingResponse(Parcel p)
    {
        var deliveredAt = p.ActualDeliveryDate;

        return new TrackingResponse
        {
            TrackingNumber = p.TrackingNumber,
            Status = p.Status.ToString(),
            RecipientCity = p.RecipientAddress.City,
            RecipientState = p.RecipientAddress.State,
            Weight = p.Weight,
            ShippedAt = p.CreatedAt.UtcDateTime,
            DeliveredAt = deliveredAt?.UtcDateTime,
            DaysInTransit = CalculateDaysInTransit(p.CreatedAt, deliveredAt),
            IsDelivered = p.Status == ParcelStatus.Delivered
        };
    }

    private static int CalculateDaysInTransit(DateTimeOffset createdAt, DateTimeOffset? deliveredAt)
    {
        var end = deliveredAt ?? DateTimeOffset.UtcNow;
        return (int)(end - createdAt).TotalDays;
    }

    private static AddressResponse MapToAddressResponse(Address a) => new()
    {
        Id = a.Id,
        Street1 = a.Street1,
        City = a.City,
        State = a.State,
        PostalCode = a.PostalCode,
        CountryCode = a.CountryCode,
        ContactName = a.ContactName,
        Phone = a.Phone
    };
}