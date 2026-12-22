using System.Globalization;
using System.Text;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;

namespace FilterHub.Application.Orders;

/// <summary>
/// Builds the wa.me link that opens WhatsApp with the order written out for the store.
/// Prices are in Syrian pounds (SYP), written "ل.س" in the Arabic message.
/// </summary>
public static class WhatsAppLink
{
    private sealed record Labels(string Title, string Currency, string Total, string Name, string Phone, string Address, string Notes);

    private static readonly Labels Arabic = new("طلب جديد من FilterHub", "ل.س", "الإجمالي", "الاسم", "الهاتف", "العنوان", "ملاحظات");
    private static readonly Labels English = new("New order from FilterHub", "SYP", "Total", "Name", "Phone", "Address", "Notes");

    public static string Build(string storeNumber, Order order, string language) =>
        $"https://wa.me/{storeNumber}?text={Uri.EscapeDataString(Message(order, language))}";

    public static string Message(Order order, string language)
    {
        var labels = language == Languages.English ? English : Arabic;
        var text = new StringBuilder();
        text.Append(labels.Title).Append('\n').Append(order.Number).Append("\n\n");
        foreach (var item in order.Items)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {item.ProductName} × {item.Quantity} = {item.UnitPrice * item.Quantity:0.00} {labels.Currency}\n");
        }

        text.Append(CultureInfo.InvariantCulture, $"{labels.Total}: {order.Total:0.00} {labels.Currency}\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{labels.Name}: {order.CustomerName}\n{labels.Phone}: {order.Phone}\n{labels.Address}: {order.Address}");
        if (!string.IsNullOrEmpty(order.Notes))
        {
            text.Append(CultureInfo.InvariantCulture, $"\n{labels.Notes}: {order.Notes}");
        }

        return text.ToString();
    }
}
