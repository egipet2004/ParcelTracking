using Microsoft.Extensions.Diagnostics.HealthChecks;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.HealthChecks;

public class DatabaseHealthCheck : IHealthCheck
{
    private readonly ParcelTrackingDbContext _dbContext;

    public DatabaseHealthCheck(ParcelTrackingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);

            if (canConnect)
            {
                return HealthCheckResult.Healthy("Database connection is active.");
            }

            return HealthCheckResult.Unhealthy("Database connection failed.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy(
                "Database connection failed.",
                exception: ex);
        }
    }
}