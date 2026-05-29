using System.ComponentModel.DataAnnotations.Schema;

namespace JxcApi.Models;

public class InventoryLog
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public int ChangeType { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal QuantityAfter { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── 展平属性，客户端可直接绑定 ──
    [NotMapped] public string ProductName => Product?.Name ?? "";
    [NotMapped] public string ProductCode => Product?.Code ?? "";
    [NotMapped] public string WarehouseName => Warehouse?.Name ?? "";
    [NotMapped] public decimal Quantity => QuantityChange;
    [NotMapped] public int Type => ChangeType;
    [NotMapped]
    public string TypeDisplay => ChangeType switch
    {
        0 => "入库",
        1 => "出库",
        _ => "其他"
    };
}
