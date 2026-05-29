using System.Text.Json.Serialization;

namespace JxcApi.Models;

public class StockCheckItem
{
    public int Id { get; set; }
    public int StockCheckId { get; set; }

    [JsonIgnore]
    public StockCheck? StockCheck { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal BookQuantity { get; set; }
    public decimal ActualQuantity { get; set; }
    public decimal Difference { get; set; }
}
