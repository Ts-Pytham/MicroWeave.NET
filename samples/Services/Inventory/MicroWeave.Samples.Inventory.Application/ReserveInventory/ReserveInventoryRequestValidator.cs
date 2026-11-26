using FluentValidation;

namespace MicroWeave.Samples.Inventory.Application.ReserveInventory;

internal sealed class ReserveInventoryRequestValidator : AbstractValidator<ReserveInventoryRequest>
{
    public ReserveInventoryRequestValidator()
    {
        RuleFor(request => request.OrderId).NotEmpty();
        RuleFor(request => request.Items).NotEmpty();
        RuleForEach(request => request.Items).NotNull().ChildRules(line =>
        {
            line.RuleFor(item => item.ProductId).NotEmpty();
            line.RuleFor(item => item.Quantity).GreaterThan(0);
        });
    }
}
