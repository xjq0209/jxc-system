using System.ComponentModel.DataAnnotations.Schema;

namespace JxcApi.Models;

public class Contract
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public int? TemplateId { get; set; }
    public ContractTemplate? Template { get; set; }
    [NotMapped] public string TemplateName => Template?.Name ?? "";
    public int Type { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    [NotMapped]
    public string CustomerName => Customer?.Name ?? "";

    public string Products { get; set; } = "[]";
    public string Content { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public int Status { get; set; }
    public DateTime? SignDate { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int CreatedBy { get; set; }
    public User? Creator { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
