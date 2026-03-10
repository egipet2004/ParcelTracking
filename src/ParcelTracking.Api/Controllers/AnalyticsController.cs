using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.Abstractions;
using ParcelTracking.Application.DTOs.Analytics;
using Asp.Versioning;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsController(IAnalyticsService analytics)
    {
        _analytics = analytics;
    }

    /// <summary>
    /// Retrieves the current count of parcels in each lifecycle status.
    /// </summary>
    /// <returns>
    /// A summary of parcel counts grouped by status for the current pipeline snapshot.
    /// </returns>
    /// <response code="200">The parcel counts by status were retrieved successfully.</response>
    /// <remarks>
    /// This endpoint returns an operational snapshot of the current parcel pipeline.
    /// Statuses with no matching parcels may still be included with a count of zero.
    /// </remarks>    
    [HttpGet("parcel-count-by-status")]
    [ProducesResponseType(typeof(List<ParcelCountByStatusDto>), StatusCodes.Status200OK)]
    [ResponseCache(CacheProfileName = "RealTime")]
    public async Task<ActionResult<List<ParcelCountByStatusDto>>> GetParcelCountByStatus()
    {
        var counts = await _analytics.GetParcelCountByStatusAsync();
        return Ok(counts);
    }

    /// <summary>
    /// Retrieves aggregated delivery performance statistics for a date range.
    /// </summary>
    /// <param name="from">
    /// The optional inclusive start of the reporting period. When omitted, the last 30 days are used.
    /// </param>
    /// <param name="to">
    /// The optional inclusive end of the reporting period. When omitted, the current UTC time is used.
    /// </param>
    /// <returns>
    /// Aggregated delivery metrics including total parcels, delivered count, in-transit count,
    /// exception count, average delivery time, and on-time delivery percentage.
    /// </returns>
    /// <response code="200">The delivery performance statistics were retrieved successfully.</response>
    /// <remarks>
    /// If no parcels match the requested period, the endpoint returns a valid response with zero values
    /// instead of an error. Responses may be cached based on the configured response cache policy.
    /// </remarks>    
    [HttpGet("delivery-performance")]
    [ProducesResponseType(typeof(DeliveryPerformanceDto), StatusCodes.Status200OK)]
    [ResponseCache(CacheProfileName = "Analytics", VaryByQueryKeys = new[] { "from", "to" })]
    public async Task<ActionResult<DeliveryPerformanceDto>> GetDeliveryPerformance(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to)
    {
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

        var performance = await _analytics.GetDeliveryPerformanceAsync(fromDate, toDate);
        return Ok(performance);
    }
}