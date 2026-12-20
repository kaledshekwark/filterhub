using FilterHub.Application.Orders;
using FilterHub.Application.Settings;
using Shouldly;

namespace FilterHub.UnitTests.Orders;

public class OrderValidatorTests
{
    private static readonly CreateOrderRequest Valid = new("Sara", "0933 123 456", "Street 1", [new(1, 1)]);

    private static List<string> Errors(CreateOrderRequest request) =>
        [.. new CreateOrderRequestValidator().Validate(request).Errors.Select(e => e.PropertyName).Distinct()];

    [Fact]
    public void Order_fields_are_checked()
    {
        Errors(Valid).ShouldBeEmpty();
        Errors(new CreateOrderRequest("", "", " ", [], new string('x', 1001), "fr"))
            .ShouldBe(["CustomerName", "Phone", "Address", "Items", "Notes", "Language"], ignoreOrder: true);
        Errors(Valid with { Items = [new(1, 1), new(1, 2)] }).ShouldBe(["Items"]);
        Errors(Valid with { Items = [null!] }).ShouldBe(["Items[0]"]);
        Errors(Valid with { Items = [.. Enumerable.Range(1, 31).Select(i => new OrderLineRequest(i, 1))] }).ShouldBe(["Items"]);
        Errors(Valid with { Items = [new(0, 1), new(2, 0), new(3, 101)] }).ShouldBe(["Items[0].ProductId", "Items[1].Quantity", "Items[2].Quantity"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("+963-933-123-456", true)]
    [InlineData("12345", false)]
    [InlineData("call me maybe", false)]
    [InlineData("٠٩٣٣١٢٣٤٥٦", false)] // the column is ASCII; the front end converts Arabic digits
    public void Phones_need_plain_digits(string phone, bool valid) => (Errors(Valid with { Phone = phone }).Count == 0).ShouldBe(valid);

    [Theory]
    [InlineData("12025550123", true)]
    [InlineData("+12025550123", false)]
    [InlineData("0933123456", false)]
    [InlineData("", false)]
    public void The_whatsapp_number_is_international(string number, bool valid) =>
        new UpdateSettingsRequestValidator().Validate(new UpdateSettingsRequest(number)).IsValid.ShouldBe(valid);
}
