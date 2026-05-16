namespace JxcApi.Models;

public class InventoryLog
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public int ChangeType { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal QuantityAfter { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
