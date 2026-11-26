using FluentValidation;

namespace MicroWeave.Samples.Orders.Application.CreateOrder;

internal sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(order => order.CustomerId).NotEmpty();
        RuleFor(order => order.Currency).NotEmpty();
        RuleFor(order => order.Lines).NotEmpty();
        RuleForEach(order => order.Lines).NotNull().ChildRules(line =>
        {
            line.RuleFor(item => item.ProductId).NotEmpty();
            line.RuleFor(item => item.Quantity).GreaterThan(0);
        });
        RuleFor(order => order.RequestKey)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(128)
            .Must(key => key.All(character => character is >= '!' and <= '~'))
            .WithMessage("The idempotency key must contain only visible ASCII characters.");
    }
}
