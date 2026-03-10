namespace ParcelTracking.Application.DTOs.Analytics;

public class ParcelCountByStatusDto
{
    public string Status { get; set; } = string.Empty;
    public int Count { get; set; }
}