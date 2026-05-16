namespace JxcApi.Models;

public class ContractTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Type { get; set; }
    public string Content { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
