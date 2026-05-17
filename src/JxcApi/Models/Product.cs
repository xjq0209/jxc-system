namespace JxcApi.Models;

public class Product
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public string Spec { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal MinStock { get; set; }
    public decimal MaxStock { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
