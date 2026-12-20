using System.Globalization;

namespace FilterHub.Application.Orders;

/// <summary>Order numbers look like AQ-20261220-0001: the UTC day, then a counter that restarts every day.</summary>
public static class OrderNumbers
{
    public static string Prefix(DateTimeOffset now) => $"AQ-{now.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}-";

    public static string Next(string prefix, string? last)
    {
        var counter = last is null ? 1 : int.Parse(last.AsSpan(prefix.Length), CultureInfo.InvariantCulture) + 1;
        return prefix + counter.ToString("D4", CultureInfo.InvariantCulture);
    }
}
