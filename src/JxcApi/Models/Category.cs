using System.Text.Json.Serialization;

namespace JxcApi.Models;

public class Category
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? ParentId { get; set; }

    [JsonIgnore]
    public Category? Parent { get; set; }

    [JsonIgnore]
    public List<Category> Children { get; set; } = new();
}
