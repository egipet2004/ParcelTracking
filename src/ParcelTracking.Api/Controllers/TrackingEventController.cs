using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Tracking;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/parcels/{parcelId:int}/events")]
public class TrackingEventsController : ControllerBase
{
    private readonly ITrackingEventService _trackingEventService;

    public TrackingEventsController(ITrackingEventService trackingEventService)
    {
        _trackingEventService = trackingEventService;
    }

    /// <summary>
    /// Adds a new tracking event to a parcel's append-only event history.
    /// </summary>
    /// <param name="parcelId">The unique identifier of the parcel.</param>
    /// <param name="request">The tracking event details to append to the parcel history.</param>
    /// <returns>The newly created tracking event.</returns>
    /// <response code="201">The tracking event was created successfully.</response>
    /// <response code="400">
    /// The request failed validation, or the event timestamp is earlier than the parcel's most recent tracking event.
    /// </response>
    /// <response code="404">No parcel with the specified identifier was found.</response>
    /// <remarks>
    /// Tracking events are append-only. Existing events are never modified or deleted.
    /// When a new event is added, the parcel's current status is synchronized in the same transaction.
    /// </remarks>    
    [HttpPost]
    [ProducesResponseType(typeof(TrackingEventDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TrackingEventDto>> Create(int parcelId, CreateTrackingEventRequest request)
    {
        try
        {
            var result = await _trackingEventService.CreateAsync(parcelId, request);
            return CreatedAtAction(nameof(GetEventHistory), new { parcelId }, result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Parcel not found",
                Detail = ex.Message,
                Status = StatusCodes.Status404NotFound
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid event timestamp",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
    }

    /// <summary>
    /// Retrieves the tracking event history for a parcel, optionally filtered by date range.
    /// </summary>
    /// <param name="parcelId">The unique identifier of the parcel.</param>
    /// <param name="from">The optional inclusive lower bound for event timestamps.</param>
    /// <param name="to">The optional inclusive upper bound for event timestamps.</param>
    /// <returns>
    /// The ordered list of tracking events for the parcel. If no events match the filter,
    /// an empty collection is returned.
    /// </returns>
    /// <response code="200">The event history was retrieved successfully.</response>
    /// <response code="400">The supplied date range is invalid.</response>
    /// <response code="404">No parcel with the specified identifier was found.</response>    
    [HttpGet]
    public async Task<ActionResult<IEnumerable<TrackingEventDto>>> GetEventHistory(
        int parcelId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to)
    {
        try
        {
            var events = await _trackingEventService.GetByParcelIdAsync(parcelId, from, to);
            return Ok(events);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Parcel not found",
                Detail = ex.Message,
                Status = StatusCodes.Status404NotFound
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid date range",
                Detail = ex.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
    }
}