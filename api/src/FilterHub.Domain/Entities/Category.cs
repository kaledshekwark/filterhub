namespace FilterHub.Domain.Entities;

public class Category
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    public List<Product> Products { get; set; } = [];
}
