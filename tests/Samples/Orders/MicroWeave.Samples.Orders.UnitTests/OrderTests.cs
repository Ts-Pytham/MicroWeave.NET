using FluentAssertions;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.UnitTests;

public sealed class OrderTests
{
    [Fact]
    public void Create_ComputesTotalAndCopiesLines()
    {
        var items = new List<OrderItem> { Item(2, 10.25m), Item(3, 1.50m) };

        var order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), items).Value;
        items.Clear();

        order.Status.Should().Be(OrderStatus.Pending);
        order.Items.Should().HaveCount(2);
        order.Total.Should().Be(Money.Create(25m, "USD").Value);
    }

    [Fact]
    public void Create_RejectsEmptyOrderAndMissingIdentity()
    {
        var empty = Order.Create(Guid.NewGuid(), Guid.NewGuid(), []);
        var anonymous = Order.Create(Guid.NewGuid(), Guid.Empty, [Item()]);

        (empty.Error?.Code).Should().Be("orders.items.required");
        (anonymous.Error?.Code).Should().Be("orders.identity.invalid");
    }

    [Fact]
    public void Create_RejectsMixingCurrenciesAndDuplicateProducts()
    {
        var usd = Item(currency: "USD");
        var mixed = Order.Create(Guid.NewGuid(), Guid.NewGuid(), [usd, Item(currency: "EUR")]);
        var repeated = Order.Create(Guid.NewGuid(), Guid.NewGuid(), [usd, usd]);

        (mixed.Error?.Code).Should().Be("orders.items.currency_mismatch");
        (repeated.Error?.Code).Should().Be("orders.items.duplicate_product");
    }

    [Fact]
    public void Create_RejectsTotalsOutsideTheSupportedRange()
    {
        var largeLine = Order.Create(Guid.NewGuid(), Guid.NewGuid(), [Item(int.MaxValue, Money.MaximumAmount)]);
        var largeSum = Order.Create(Guid.NewGuid(), Guid.NewGuid(), [Item(amount: Money.MaximumAmount), Item()]);

        (largeLine.Error?.Code).Should().Be("orders.total.out_of_range");
        (largeSum.Error?.Code).Should().Be("orders.total.out_of_range");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Values_RejectNonPositiveAmountsAndQuantities(int value)
    {
        var invalidPrice = Money.Create(value, "USD");
        var invalidQuantity = OrderItem.Create(Guid.NewGuid(), value, Money.Create(5m, "USD").Value);

        (invalidPrice.Error?.Code).Should().Be("orders.money.amount");
        (invalidQuantity.Error?.Code).Should().Be("orders.item.invalid");
    }

    [Fact]
    public void Values_RejectFractionalCentsAndNonCanonicalCurrency()
    {
        (Money.Create(1.001m, "USD").Error?.Code).Should().Be("orders.money.amount");
        (Money.Create(1m, "Usd").Error?.Code).Should().Be("orders.money.currency");
        (Money.Create(1m, "U$D").Error?.Code).Should().Be("orders.money.currency");
    }

    [Fact]
    public void Confirm_RequiresReservationAndPaymentAndLeavesAConfirmedOrderTerminal()
    {
        var order = NewOrder();

        order.MarkPaymentPending().IsSuccess.Should().BeFalse();
        order.Confirm().IsSuccess.Should().BeFalse();
        order.Status.Should().Be(OrderStatus.Pending);
        order.MarkInventoryReserved().IsSuccess.Should().BeTrue();
        order.Confirm().IsSuccess.Should().BeFalse();
        order.MarkPaymentPending().IsSuccess.Should().BeTrue();
        order.Confirm().IsSuccess.Should().BeTrue();
        order.Confirm().IsSuccess.Should().BeTrue();
        order.RequestCancellation().IsSuccess.Should().BeFalse();
        order.Status.Should().Be(OrderStatus.Confirmed);
    }

    [Fact]
    public void RejectForUnavailableStock_PreservesReasonAndIgnoresLateProgress()
    {
        var order = NewOrder();

        order.RejectForUnavailableStock().IsSuccess.Should().BeTrue();
        order.RejectForUnavailableStock().IsSuccess.Should().BeTrue();
        order.MarkInventoryReserved().IsSuccess.Should().BeFalse();
        order.RejectForDeclinedPayment().IsSuccess.Should().BeFalse();
        order.RejectionReason.Should().Be(OrderRejectionReason.InventoryUnavailable);
        order.Status.Should().Be(OrderStatus.Rejected);
        order.RequiresInventoryRelease.Should().BeFalse();
    }

    [Fact]
    public void RejectForDeclinedPayment_WaitsForInventoryRelease()
    {
        var order = NewOrderAwaitingPayment();

        order.RejectForDeclinedPayment().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.RejectionPending);
        order.RejectionReason.Should().Be(OrderRejectionReason.PaymentDeclined);
        order.RequiresInventoryRelease.Should().BeTrue();
        order.RequiresPaymentCompensation.Should().BeFalse();
        order.Confirm().IsSuccess.Should().BeFalse();

        order.ConfirmInventoryRelease().IsSuccess.Should().BeTrue();
        order.RejectForDeclinedPayment().IsSuccess.Should().BeTrue();
        order.ConfirmInventoryRelease().IsSuccess.Should().BeTrue();
        order.RejectForUnavailableStock().IsSuccess.Should().BeFalse();
        order.Status.Should().Be(OrderStatus.Rejected);
    }

    [Fact]
    public void CancelPendingOrder_WaitsForReleaseEvenBeforeTheReservationReply()
    {
        var order = NewOrder();

        order.RequestCancellation().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.CancellationPending);
        order.RequiresInventoryRelease.Should().BeTrue();
        order.RequiresPaymentCompensation.Should().BeFalse();
        order.MarkInventoryReserved().IsSuccess.Should().BeFalse();
        order.ConfirmInventoryRelease().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancelWithPaymentInFlight_RequiresBothAcknowledgements(bool inventoryFirst)
    {
        var order = NewOrderAwaitingPayment();

        order.RequestCancellation().IsSuccess.Should().BeTrue();
        order.RequiresInventoryRelease.Should().BeTrue();
        order.RequiresPaymentCompensation.Should().BeTrue();
        order.Confirm().IsSuccess.Should().BeFalse();

        var first = inventoryFirst ? order.ConfirmInventoryRelease() : order.ConfirmPaymentCompensation();
        first.IsSuccess.Should().BeTrue();
        order.RequestCancellation().IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.CancellationPending);
        order.RequiresInventoryRelease.Should().Be(!inventoryFirst);
        order.RequiresPaymentCompensation.Should().Be(inventoryFirst);

        var second = inventoryFirst ? order.ConfirmPaymentCompensation() : order.ConfirmInventoryRelease();
        second.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.ConfirmInventoryRelease().IsSuccess.Should().BeTrue();
        order.ConfirmPaymentCompensation().IsSuccess.Should().BeTrue();
        order.Confirm().IsSuccess.Should().BeFalse();
    }

    private static Order NewOrder() => Order.Create(Guid.NewGuid(), Guid.NewGuid(), [Item()]).Value;

    private static Order NewOrderAwaitingPayment()
    {
        var order = NewOrder();
        order.MarkInventoryReserved().IsSuccess.Should().BeTrue();
        order.MarkPaymentPending().IsSuccess.Should().BeTrue();
        return order;
    }

    private static OrderItem Item(int quantity = 1, decimal amount = 1m, string currency = "USD") =>
        OrderItem.Create(Guid.NewGuid(), quantity, Money.Create(amount, currency).Value).Value;
}
