using FilterHub.Application.Common;
using FluentValidation;

namespace FilterHub.Application.Orders;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public const int MaxLines = 30;
    public const int MaxQuantity = 100;

    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30)
            .Matches(@"^\+?[0-9][0-9 \-]{6,}$").WithMessage("Use digits, spaces and hyphens, with an optional + in front.");
        RuleFor(x => x.Address).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Language).Must(Languages.IsSupported).WithMessage("Use ar or en.");
        RuleFor(x => x.Items).NotEmpty()
            .Must(items => items is null || items.Count <= MaxLines).WithMessage($"At most {MaxLines} different products per order.")
            .Must(items => items is null || items.Where(i => i is not null).GroupBy(i => i.ProductId).All(g => g.Count() == 1))
            .WithMessage("List each product once.");
        RuleForEach(x => x.Items).NotNull().ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId).GreaterThan(0);
            line.RuleFor(l => l.Quantity).InclusiveBetween(1, MaxQuantity);
        });
    }
}

public sealed class UpdateOrderStatusRequestValidator : AbstractValidator<UpdateOrderStatusRequest>
{
    public UpdateOrderStatusRequestValidator() => RuleFor(x => x.Status).NotNull().IsInEnum();
}

public sealed class OrderListQueryValidator : PagedQueryValidator<OrderListQuery>;
