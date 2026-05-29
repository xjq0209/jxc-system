using System.ComponentModel.DataAnnotations.Schema;

namespace JxcApi.Models;

public class Inventory
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal Quantity { get; set; }

    [NotMapped]
    public string ProductCode => Product?.Code ?? "";
    [NotMapped]
    public string ProductName => Product?.Name ?? "";
    [NotMapped]
    public string Spec => Product?.Spec ?? "";
    [NotMapped]
    public string Unit => Product?.Unit ?? "";
    [NotMapped]
    public string WarehouseName => Warehouse?.Name ?? "";
    [NotMapped]
    public decimal MinStock => Product?.MinStock ?? 0;
    [NotMapped]
    public decimal MaxStock => Product?.MaxStock ?? 0;
}
