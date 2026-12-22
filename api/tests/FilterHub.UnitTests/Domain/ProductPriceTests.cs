using FilterHub.Domain.Entities;
using Shouldly;

namespace FilterHub.UnitTests.Domain;

public class ProductPriceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Without_an_offer_the_list_price_applies() => new Product { Price = 100m }.CurrentPrice(Now).ShouldBe(100m);

    [Theory]
    [InlineData(1, 80)] // still running
    [InlineData(0, 100)] // ends exactly now: over
    [InlineData(-1, 100)] // expired
    public void The_offer_price_applies_only_before_its_end(int secondsLeft, int expected) =>
        new Product { Price = 100m, OfferPrice = 80m, OfferEndsAt = Now.AddSeconds(secondsLeft) }.CurrentPrice(Now).ShouldBe(expected);

    [Fact]
    public void An_offer_without_an_end_date_never_applies() =>
        new Product { Price = 100m, OfferPrice = 80m }.CurrentPrice(Now).ShouldBe(100m);
}
