using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Tracking;
using ParcelTracking.Application.Services;
using ParcelTracking.Application.Exceptions;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/tracking")]
public class TrackingController : ControllerBase
{
    private readonly IParcelService _parcelService;

    public TrackingController(IParcelService parcelService)
    {
        _parcelService = parcelService;
    }

    /// <summary>
    /// Retrieves the public tracking view of a parcel by its tracking number.
    /// </summary>
    /// <param name="trackingNumber">The human-readable tracking number of the parcel.</param>
    /// <returns>
    /// The public tracking information, including parcel status,
    /// destination city and state, transit time, and delivery state.
    /// </returns>
    /// <response code="200">The tracking information was found and returned successfully.</response>
    /// <response code="404">No parcel exists with the specified tracking number.</response>    
    [HttpGet("{trackingNumber}")]
    public async Task<ActionResult<TrackingResponse>> GetByTrackingNumber(string trackingNumber)
    {
        try
        {
            var tracking = await _parcelService.GetByTrackingNumberAsync(trackingNumber);
            return Ok(tracking);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Tracking Number Not Found",
                statusCode: StatusCodes.Status404NotFound,
                extensions: new Dictionary<string, object?>
                {
                    ["trackingNumber"] = ex.TrackingNumber
                });
        }
    }
}