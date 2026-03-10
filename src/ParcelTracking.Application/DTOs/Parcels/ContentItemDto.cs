namespace ParcelTracking.Application.DTOs.Parcels;

public class ContentItemDto
{
    public string HsCode { get; set; } = string.Empty;     
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitValue { get; set; }
    public string Currency { get; set; } = "USD";            
    public decimal Weight { get; set; }
    public string WeightUnit { get; set; } = string.Empty;   
    public string CountryOfOrigin { get; set; } = string.Empty; 
}