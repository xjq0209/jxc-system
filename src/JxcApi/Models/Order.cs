namespace JxcApi.Models;

public class Order
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public int OrderType { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? ContractId { get; set; }
    public Contract? Contract { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal TotalAmount { get; set; }
    public int Status { get; set; }
    public int CreatedBy { get; set; }
    public User? Creator { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? ApprovedBy { get; set; }
    public User? Approver { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public List<OrderItem> Items { get; set; } = new();
}
