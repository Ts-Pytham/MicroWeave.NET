using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Domain;

public sealed class Order
{
    private readonly List<OrderItem> _items = [];

    private Order()
    {
    }

    private Order(Guid id, Guid customerId, OrderItem[] items, Money total)
    {
        Id = id;
        CustomerId = customerId;
        _items.AddRange(items);
        Total = total;
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    public Money Total { get; private set; } = null!;

    public OrderStatus Status { get; private set; } = OrderStatus.Pending;

    public OrderRejectionReason? RejectionReason { get; private set; }

    public bool RequiresInventoryRelease { get; private set; }

    public bool RequiresPaymentCompensation { get; private set; }

    public static Result<Order> Create(Guid id, Guid customerId, IEnumerable<OrderItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (id == Guid.Empty || customerId == Guid.Empty)
        {
            return InvalidOrder("orders.identity.invalid", "An order requires both an order ID and a customer ID.");
        }

        var orderItems = items.ToArray();
        if (orderItems.Length == 0 || orderItems.Any(item => item is null))
        {
            return InvalidOrder("orders.items.required", "An order requires at least one valid line.");
        }

        var currency = orderItems[0].UnitPrice.Currency;
        var productIds = new HashSet<Guid>();
        var total = 0m;
        foreach (var item in orderItems)
        {
            if (!productIds.Add(item.ProductId))
            {
                return InvalidOrder("orders.items.duplicate_product", "Each product may appear on only one order line.");
            }

            if (item.UnitPrice.Currency != currency)
            {
                return InvalidOrder("orders.items.currency_mismatch", "Every order line must use the same currency.");
            }

            var lineTotal = item.UnitPrice.Amount * item.Quantity;
            if (lineTotal > Money.MaximumAmount - total)
            {
                return InvalidOrder("orders.total.out_of_range", "The order total exceeds the supported amount.");
            }

            total += lineTotal;
        }

        return Result<Order>.Success(new Order(id, customerId, orderItems, Money.Create(total, currency).Value));
    }

    public Result MarkInventoryReserved() => Move(OrderStatus.Pending, OrderStatus.InventoryReserved);

    public Result MarkPaymentPending() => Move(OrderStatus.InventoryReserved, OrderStatus.PaymentPending);

    public Result Confirm() => Move(OrderStatus.PaymentPending, OrderStatus.Confirmed);

    public Result RejectForUnavailableStock()
    {
        if (Status == OrderStatus.Rejected && RejectionReason == OrderRejectionReason.InventoryUnavailable)
        {
            return Result.Success();
        }

        if (Status != OrderStatus.Pending)
        {
            return InvalidTransition(OrderStatus.Rejected);
        }

        RejectionReason = OrderRejectionReason.InventoryUnavailable;
        Status = OrderStatus.Rejected;
        return Result.Success();
    }

    public Result RejectForDeclinedPayment()
    {
        if ((Status is OrderStatus.RejectionPending or OrderStatus.Rejected) && RejectionReason == OrderRejectionReason.PaymentDeclined)
        {
            return Result.Success();
        }

        if (Status != OrderStatus.PaymentPending)
        {
            return InvalidTransition(OrderStatus.RejectionPending);
        }

        RequiresInventoryRelease = true;
        RejectionReason = OrderRejectionReason.PaymentDeclined;
        Status = OrderStatus.RejectionPending;
        return Result.Success();
    }

    public Result RequestCancellation()
    {
        if (Status is OrderStatus.CancellationPending or OrderStatus.Cancelled)
        {
            return Result.Success();
        }

        if (Status is not (OrderStatus.Pending or OrderStatus.InventoryReserved or OrderStatus.PaymentPending))
        {
            return InvalidTransition(OrderStatus.CancellationPending);
        }

        // Inventory can be reserved before its acknowledgement reaches Orders.
        RequiresInventoryRelease = true;
        RequiresPaymentCompensation = Status == OrderStatus.PaymentPending;
        Status = OrderStatus.CancellationPending;
        return Result.Success();
    }

    public Result ConfirmInventoryRelease()
    {
        if (Status is OrderStatus.Cancelled or OrderStatus.Rejected)
        {
            return Result.Success();
        }

        if (Status is not (OrderStatus.CancellationPending or OrderStatus.RejectionPending))
        {
            return Result.Failure(new Error("orders.inventory_release.unexpected", "No inventory release is pending.", ErrorKind.Conflict));
        }

        RequiresInventoryRelease = false;
        CompleteCompensation();
        return Result.Success();
    }

    public Result ConfirmPaymentCompensation()
    {
        if (Status == OrderStatus.Cancelled)
        {
            return Result.Success();
        }

        if (Status != OrderStatus.CancellationPending)
        {
            return Result.Failure(new Error("orders.payment_compensation.unexpected", "No payment compensation is pending.", ErrorKind.Conflict));
        }

        RequiresPaymentCompensation = false;
        CompleteCompensation();
        return Result.Success();
    }

    private Result Move(OrderStatus expected, OrderStatus next)
    {
        if (Status == next)
        {
            return Result.Success();
        }

        if (Status != expected)
        {
            return InvalidTransition(next);
        }

        Status = next;
        return Result.Success();
    }

    private void CompleteCompensation()
    {
        if (!RequiresInventoryRelease && !RequiresPaymentCompensation)
        {
            Status = Status == OrderStatus.CancellationPending ? OrderStatus.Cancelled : OrderStatus.Rejected;
        }
    }

    private Result InvalidTransition(OrderStatus next) =>
        Result.Failure(new Error("orders.transition.conflict", $"Order cannot move from {Status} to {next}.", ErrorKind.Conflict));

    private static Result<Order> InvalidOrder(string code, string message) =>
        Result<Order>.Failure(new Error(code, message, ErrorKind.Validation));
}
