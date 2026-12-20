namespace FilterHub.Domain.Entities;

public class Setting
{
    public const string WhatsAppNumber = "WhatsAppNumber";

    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
