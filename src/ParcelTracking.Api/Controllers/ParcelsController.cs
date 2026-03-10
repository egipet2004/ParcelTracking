using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.EntityFrameworkCore;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Application.Exceptions;
using ParcelTracking.Application.Results;
using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Application.DTOs.DeliveryEstimates;
using Asp.Versioning;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Parcels")]
public class ParcelsController : ControllerBase
{
    private readonly IParcelService _parcelService;
    private readonly IParcelTrackingDbContext _db;
    private readonly IDeliveryConfirmationService _deliveryConfirmationService;

    public ParcelsController(
        IParcelService parcelService,
        IParcelTrackingDbContext db,
        IDeliveryConfirmationService deliveryConfirmationService)
    {
        _parcelService = parcelService;
        _db = db;
        _deliveryConfirmationService = deliveryConfirmationService;
    }

    /// <summary>
    /// Registers a new parcel in the tracking system.
    /// </summary>
    /// <param name="request">
    /// The parcel registration details, including shipper and recipient addresses,
    /// service type, package measurements, declared value, and content items.
    /// </param>
    /// <returns>
    /// The newly registered parcel, including its generated tracking number,
    /// initial status, and estimated delivery date.
    /// </returns>
    /// <response code="201">The parcel was registered successfully.</response>
    /// <response code="400">
    /// The request body failed validation, or one or more content items were invalid.
    /// </response>
    /// <response code="404">
    /// The specified shipper or recipient address was not found.
    /// </response>
    /// <remarks>
    /// Registering a parcel also creates the initial tracking event with the
    /// <c>LabelCreated</c> status and records the parcel atomically with that event.
    /// </remarks>    
    [HttpPost]
    [ProducesResponseType(typeof(ParcelResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterParcelRequest request)
    {
        try
        {
            var response = await _parcelService.RegisterAsync(request);
            return Created($"/api/tracking/{response.TrackingNumber}", response);
        }
        catch (InvalidOperationException ex)
        {
            var msg = ex.Message ?? "Invalid operation";
            if (msg.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound(new { message = msg });

            return BadRequest(new { message = msg });
        }
    }

    /// <summary>
    /// Retrieves the full internal details of a parcel by its unique identifier.
    /// </summary>
    /// <param name="id">The unique database identifier of the parcel.</param>
    /// <returns>
    /// The parcel details, including shipper and recipient addresses,
    /// content items, and calculated transit information.
    /// </returns>
    /// <response code="200">The parcel was found and returned successfully.</response>
    /// <response code="404">No parcel exists with the specified identifier.</response>    
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ParcelDetailResponse>> GetById(int id)
    {
        try
        {
            var parcel = await _parcelService.GetByIdAsync(id);
            return Ok(parcel);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    /// <summary>
    /// Applies a JSON Patch document to update a parcel.
    /// </summary>
    /// <param name="id">The unique identifier of the parcel to update.</param>
    /// <param name="patchDoc">The JSON Patch document describing the operations to apply.</param>
    /// <returns>The updated parcel after the patch has been applied successfully.</returns>
    /// <response code="200">The patch was applied successfully.</response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <response code="422">
    /// The patch document was well-formed but could not be processed because it violated business rules,
    /// targeted an invalid field, or attempted to modify a parcel in a terminal state.
    /// </response>
    /// <remarks>
    /// This endpoint uses JSON Patch (RFC 6902) and expects the
    /// <c>application/json-patch+json</c> content type. Status changes must follow
    /// the parcel lifecycle state machine, and parcels in terminal states cannot be modified.
    /// </remarks>    
    [HttpPatch("{id:int}")]
    [Consumes("application/json-patch+json")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Patch(int id, [FromBody] JsonPatchDocument<ParcelPatchModel> patchDoc)
    {
        var result = await _parcelService.UpdateStatusAsync(id, patchDoc);

        if (result is null)
        {
            return NotFound(new
            {
                error = "not_found",
                message = $"Parcel with ID '{id}' was not found"
            });
        }

        return Ok(result);
    }

    /// <summary>
    /// Searches parcels using dynamic filters, sorting, and cursor-based pagination.
    /// </summary>
    /// <param name="searchParams">
    /// The optional search criteria, including parcel status, service type, date range,
    /// city, country, keyword, sort options, page size, and cursor.
    /// </param>
    /// <returns>
    /// A paginated result containing the matching parcels and pagination metadata,
    /// including total count, current cursor, next cursor, and whether another page exists.
    /// </returns>
    /// <response code="200">The parcel search was completed successfully.</response>
    /// <response code="400">One or more search parameters are logically invalid, such as an invalid date range.</response>
    /// <remarks>
    /// This endpoint uses cursor-based pagination rather than offset pagination.
    /// The server clamps <c>PageSize</c> to supported bounds instead of rejecting the request.
    /// Invalid cursors should be handled gracefully by starting from the first page.
    /// </remarks>    
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ResponseCache(Duration = 30, VaryByQueryKeys = ["*"])]
    public async Task<ActionResult<PagedResult<ParcelListItemResponse>>> Search([FromQuery] ParcelSearchParams searchParams)
    {
        var result = await _parcelService.SearchParcelsAsync(searchParams);
        return Ok(result);
    }

    /// <summary>
    /// Creates a delivery confirmation for a parcel identified by its tracking number.
    /// </summary>
    /// <param name="trackingNumber">The human-readable tracking number of the parcel.</param>
    /// <param name="request">
    /// The proof-of-delivery details, including who received the parcel,
    /// where it was delivered, the optional signature image, and the delivery timestamp.
    /// </param>
    /// <returns>The newly created delivery confirmation.</returns>
    /// <response code="201">The delivery confirmation was created successfully.</response>
    /// <response code="400">
    /// The request data is invalid, or the parcel is not in a status that allows delivery confirmation.
    /// </response>
    /// <response code="404">No parcel with the specified tracking number was found.</response>
    /// <response code="409">A delivery confirmation already exists for the parcel.</response>
    /// <remarks>
    /// Creating a delivery confirmation also creates a <c>Delivered</c> tracking event,
    /// updates the parcel status to <c>Delivered</c>, and sets the actual delivery date
    /// in the same transaction.
    /// </remarks>    
    [HttpPost("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(typeof(DeliveryConfirmationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateDeliveryConfirmation(
        string trackingNumber,
        [FromBody] CreateDeliveryConfirmationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ReceivedBy))
            return BadRequest(new { message = "'ReceivedBy' is required." });

        if (string.IsNullOrWhiteSpace(request.DeliveryLocation))
            return BadRequest(new { message = "'DeliveryLocation' is required." });

        if (request.DeliveredAt > DateTimeOffset.UtcNow)
            return BadRequest(new { message = "'DeliveredAt' cannot be in the future." });

        if (request.SignatureImage is not null)
        {
            try
            {
                Convert.FromBase64String(request.SignatureImage);
            }
            catch (FormatException)
            {
                return BadRequest(new { message = "'SignatureImage' is not valid base64." });
            }
        }
        var parcel = await _db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            return NotFound(new { message = $"Parcel '{trackingNumber}' not found." });
        }
        try
        {
            var result = await _deliveryConfirmationService.CreateAsync(parcel.Id, request);

            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = ex.Message, trackingNumber });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Retrieves the full proof-of-delivery details for a parcel by its tracking number.
    /// </summary>
    /// <param name="trackingNumber">The human-readable tracking number of the parcel.</param>
    /// <returns>
    /// The delivery confirmation details, including recipient information,
    /// delivery location, optional signature image, estimated delivery date,
    /// and the calculated on-time delivery flag.
    /// </returns>
    /// <response code="200">The delivery confirmation was found and returned successfully.</response>
    /// <response code="404">
    /// No parcel with the specified tracking number was found, or the parcel does not yet have a delivery confirmation.
    /// </response>   
    [HttpGet("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeliveryConfirmation(
        string trackingNumber,
        [FromServices] IParcelTrackingDbContext db,
        [FromServices] IDeliveryConfirmationService deliveryService)
    {
        var parcel = await db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            return NotFound(new { message = $"Parcel '{trackingNumber}' not found." });
        }

        var confirmation = await deliveryService.GetDetailByParcelIdAsync(parcel.Id);

        if (confirmation is null)
        {
            return NotFound(new { message = $"No delivery confirmation exists for parcel '{trackingNumber}'." });
        }

        return Ok(confirmation);
    }

    /// <summary>
    /// Reports a delivery exception for a parcel and transitions it to Exception status.
    /// </summary>
    /// <param name="id">The unique identifier of the parcel.</param>
    /// <param name="request">The exception reason to record for the failed delivery attempt.</param>
    /// <returns>The updated parcel after the exception has been recorded.</returns>
    /// <response code="200">The delivery exception was recorded successfully.</response>
    /// <response code="400">
    /// The request is invalid, or the parcel is not in a status that allows an exception to be reported.
    /// </response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <remarks>
    /// Reporting an exception increments the parcel's delivery attempt count and creates a
    /// <c>DeliveryAttempted</c> tracking event with the exception reason and location details.
    /// </remarks>   
    [HttpPost("{id:int}/exception")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReportException(
        int id,
        [FromBody] ReportExceptionRequest request)
    {
        var parcel = await _db.Parcels
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
            return NotFound(new { message = "Parcel not found" });

        if (parcel.Status != ParcelStatus.InTransit &&
            parcel.Status != ParcelStatus.OutForDelivery)
        {
            return BadRequest(new
            {
                message = $"Cannot report exception for parcel in {parcel.Status} status"
            });
        }

        parcel.Status = ParcelStatus.Exception;
        parcel.DeliveryAttempts += 1;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.DeliveryAttempted,
            Timestamp = DateTimeOffset.UtcNow,
            Description = $"Delivery exception: {request.Reason}",
            DelayReason = request.Reason.ToString(),
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode
        };

        _db.TrackingEvents.Add(trackingEvent);

        await _db.SaveChangesAsync();
        return Ok(await _parcelService.GetByIdAsync(parcel.Id));
    }

    /// <summary>
    /// Schedules a redelivery attempt for a parcel currently in Exception status.
    /// </summary>
    /// <param name="id">The unique identifier of the parcel.</param>
    /// <param name="request">The new estimated delivery date for the next delivery attempt.</param>
    /// <returns>The updated parcel after the retry workflow has been processed.</returns>
    /// <response code="200">The retry was scheduled successfully.</response>
    /// <response code="400">
    /// The parcel is not eligible for retry, the new estimated delivery date is invalid,
    /// or the maximum number of delivery attempts has already been reached.
    /// </response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <remarks>
    /// If the parcel has reached the maximum number of delivery attempts, the retry is rejected,
    /// the parcel is automatically transitioned to <c>Returned</c>, and a return tracking event is created.
    /// Otherwise, the parcel returns to <c>InTransit</c> and a redelivery tracking event is recorded.
    /// </remarks>    
    [HttpPost("{id:int}/retry")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RetryDelivery(
        int id,
        [FromBody] RetryDeliveryRequest request)
    {
        const int MaxDeliveryAttempts = 3;
        var parcel = await _db.Parcels
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
            return NotFound(new { message = "Parcel not found" });
        if (parcel.Status != ParcelStatus.Exception)
        {
            return BadRequest(new
            {
                message = $"Cannot retry delivery for parcel in {parcel.Status} status. Only parcels in Exception status can be retried."
            });
        }
        if (request.NewEstimatedDeliveryDate <= DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "New estimated delivery date must be in the future" });
        }

        if (parcel.DeliveryAttempts >= MaxDeliveryAttempts)
        {
            parcel.Status = ParcelStatus.Returned;
            parcel.UpdatedAt = DateTimeOffset.UtcNow;

            var returnEvent = new TrackingEvent
            {
                ParcelId = parcel.Id,
                EventType = EventType.Returned,
                Timestamp = DateTimeOffset.UtcNow,
                Description = $"Parcel returned to sender after {MaxDeliveryAttempts} failed delivery attempts",
                LocationCity = parcel.RecipientAddress?.City,
                LocationState = parcel.RecipientAddress?.State,
                LocationCountry = parcel.RecipientAddress?.CountryCode
            };

            _db.TrackingEvents.Add(returnEvent);
            await _db.SaveChangesAsync();

            return BadRequest(new
            {
                message = $"Maximum delivery attempts ({MaxDeliveryAttempts}) reached. Parcel has been returned to sender.",
                parcel = await _parcelService.GetByIdAsync(parcel.Id)
            });
        }
        parcel.Status = ParcelStatus.InTransit;
        parcel.EstimatedDeliveryDate = request.NewEstimatedDeliveryDate;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        var retryEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.InTransit,
            Timestamp = DateTimeOffset.UtcNow,
            Description = $"Redelivery scheduled. New estimated delivery: {request.NewEstimatedDeliveryDate:yyyy-MM-dd}",
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode
        };

        _db.TrackingEvents.Add(retryEvent);
        await _db.SaveChangesAsync();

        return Ok(await _parcelService.GetByIdAsync(parcel.Id));
    }

    /// <summary>
    /// Retrieves all parcels that are currently in Exception status.
    /// </summary>
    /// <returns>
    /// A list of parcels requiring operational attention, ordered by the oldest exception first.
    /// </returns>
    /// <response code="200">The exception parcels were retrieved successfully.</response>
    /// <remarks>
    /// If no parcels are currently in Exception status, the endpoint returns an empty collection.
    /// </remarks>    
    [HttpGet("exceptions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetExceptionParcels()
    {
        var parcels = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Where(p => p.Status == ParcelStatus.Exception)
            .OrderBy(p => p.UpdatedAt)
            .ToListAsync();

        var result = new List<ParcelDetailResponse>();
        foreach (var p in parcels)
            result.Add(await _parcelService.GetByIdAsync(p.Id));

        return Ok(result);
    }

    /// <summary>
    /// Retrieves the estimated delivery window for a parcel.
    /// </summary>
    /// <param name="id">The unique identifier of the parcel.</param>
    /// <returns>
    /// The delivery estimate for the parcel, including the earliest and latest delivery dates,
    /// confidence level, service type, and whether the shipment is international.
    /// </returns>
    /// <response code="200">The delivery estimate was calculated successfully.</response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <remarks>
    /// This endpoint returns a delivery time window rather than a single date.
    /// The confidence level reflects how reliable the estimate is based on the parcel's current status.
    /// </remarks>    
    [HttpGet("{id:int}/delivery-estimate")]
    [ProducesResponseType(typeof(EstimatedDeliveryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeliveryEstimate(int id)
    {
        var estimate = await _parcelService.CalculateEstimatedDeliveryAsync(id);
        if (estimate is null)
            return NotFound(new { message = "Parcel not found" });

        return Ok(estimate);
    }

    /// <summary>
    /// Recalculates the delivery estimate for a parcel and updates the stored estimated delivery date.
    /// </summary>
    /// <param name="id">The unique identifier of the parcel.</param>
    /// <returns>
    /// The recalculated delivery estimate, including the updated earliest and latest delivery dates,
    /// confidence level, service type, and whether the shipment is international.
    /// </returns>
    /// <response code="200">The delivery estimate was recalculated successfully.</response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <remarks>
    /// Recalculation uses the most recent tracking event as the starting point when available.
    /// The parcel's stored <c>EstimatedDeliveryDate</c> is updated to the latest delivery date
    /// from the recalculated window.
    /// </remarks>    
    [HttpPut("{id:int}/delivery-estimate/recalculate")]
    [ProducesResponseType(typeof(EstimatedDeliveryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecalculateDeliveryEstimate(int id)
    {
        var estimate = await _parcelService.RecalculateEstimatedDeliveryAsync(id);
        if (estimate is null)
            return NotFound(new { message = "Parcel not found" });

        return Ok(estimate);
    }
}