namespace FilterHub.Domain.Entities;

/// <summary>One line of a product's specification table, e.g. "Stages: 7".</summary>
public class ProductSpec
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
