namespace JxcApi.Models;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Order? Order { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
}
