using FluentAssertions;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.UnitTests;

public sealed class InventoryReservationTests
{
    [Fact]
    public void Reserve_ReplaysIdenticalLinesInEitherOrderWithoutHoldingMoreStock()
    {
        var first = Stock(5);
        var second = Stock(7);
        var stock = Index(first, second);
        var reservation = NewReservation();
        var firstLine = Line(first, 2);
        var secondLine = Line(second, 3);

        reservation.Reserve([firstLine, secondLine], stock).IsSuccess.Should().BeTrue();
        reservation.Reserve([secondLine, firstLine], stock).IsSuccess.Should().BeTrue();
        (reservation.Reserve([firstLine, Line(second, 4)], stock).Error?.Code).Should().Be("inventory.reservation.request_conflict");

        reservation.Status.Should().Be(ReservationStatus.Reserved);
        first.ReservedQuantity.Should().Be(2);
        second.ReservedQuantity.Should().Be(3);
        first.OnHandQuantity.Should().Be(5);
        second.OnHandQuantity.Should().Be(7);
    }

    [Fact]
    public void Reserve_RejectsAllLinesWhenStockIsShortAndReplaysThatRejectionAfterRestock()
    {
        var available = ProductStock.Create(Guid.Parse("00000000-0000-0000-0000-000000000001"), 5).Value;
        var unavailable = ProductStock.Create(Guid.Parse("00000000-0000-0000-0000-000000000002"), 1).Value;
        var stock = Index(available, unavailable);
        var reservation = NewReservation();
        ReservationItem[] items = [Line(available, 4), Line(unavailable, 2)];

        var rejected = reservation.Reserve(items, stock);

        (rejected.Error?.Code).Should().Be("inventory.stock.insufficient");
        reservation.Status.Should().Be(ReservationStatus.Rejected);
        available.ReservedQuantity.Should().Be(0);
        unavailable.ReservedQuantity.Should().Be(0);
        unavailable.Restock(5).IsSuccess.Should().BeTrue();
        reservation.Reserve(items, stock).Error.Should().Be(rejected.Error);
        unavailable.ReservedQuantity.Should().Be(0);
    }

    [Fact]
    public void Reserve_RejectsDemandBeyondTheStockLeftByAnotherOrder()
    {
        var product = Stock(5);
        var stock = Index(product);

        NewReservation().Reserve([Line(product, 4)], stock).IsSuccess.Should().BeTrue();
        (NewReservation().Reserve([Line(product, 2)], stock).Error?.Code).Should().Be("inventory.stock.insufficient");

        product.AvailableQuantity.Should().Be(1);
        product.ReservedQuantity.Should().Be(4);
    }

    [Fact]
    public void Release_OnlyReleasesThisOrdersUnitsAndIsIdempotent()
    {
        var product = Stock(10);
        var stock = Index(product);
        var reservation = NewReservation();
        reservation.Reserve([Line(product, 3)], stock).IsSuccess.Should().BeTrue();
        NewReservation().Reserve([Line(product, 5)], stock).IsSuccess.Should().BeTrue();

        reservation.Release(stock).IsSuccess.Should().BeTrue();
        reservation.Release(stock).IsSuccess.Should().BeTrue();
        reservation.Status.Should().Be(ReservationStatus.Released);
        product.AvailableQuantity.Should().Be(5);
        product.ReservedQuantity.Should().Be(5);
    }

    [Fact]
    public void Release_DoesNotPartiallyReleaseWhenThePersistedStockIsMissing()
    {
        var first = Stock(3);
        var second = Stock(4);
        var stock = Index(first, second);
        var reservation = NewReservation();
        reservation.Reserve([Line(first, 2), Line(second, 2)], stock).IsSuccess.Should().BeTrue();

        (reservation.Release(Index(first)).Error?.Code).Should().Be("inventory.stock.not_found");

        reservation.Status.Should().Be(ReservationStatus.Reserved);
        first.ReservedQuantity.Should().Be(2);
        second.ReservedQuantity.Should().Be(2);
        reservation.Release(stock).IsSuccess.Should().BeTrue();
        first.ReservedQuantity.Should().Be(0);
        second.ReservedQuantity.Should().Be(0);
    }

    [Fact]
    public void Release_BeforeReservePreventsALateReservation()
    {
        var product = Stock(5);
        var stock = Index(product);
        var reservation = NewReservation();

        reservation.Release(stock).IsSuccess.Should().BeTrue();
        (reservation.Reserve([Line(product, 2)], stock).Error?.Code).Should().Be("inventory.reservation.released");

        reservation.Status.Should().Be(ReservationStatus.Released);
        product.AvailableQuantity.Should().Be(5);
    }

    [Fact]
    public void Reserve_RejectsInvalidLinesWithoutConsumingTheOperation()
    {
        var product = Stock(5);
        var stock = Index(product);
        var reservation = NewReservation();
        var line = Line(product, 2);

        (reservation.Reserve([], stock).Error?.Code).Should().Be("inventory.reservation.items");
        (reservation.Reserve([line, line], stock).Error?.Code).Should().Be("inventory.reservation.items");
        reservation.Status.Should().Be(ReservationStatus.Pending);
        product.ReservedQuantity.Should().Be(0);
        reservation.Reserve([line], stock).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void StockAndLineFactories_EnforceValidQuantitiesAndIds()
    {
        var full = Stock(int.MaxValue);

        full.Restock(1).IsSuccess.Should().BeFalse();
        full.Restock(0).IsSuccess.Should().BeFalse();
        full.AvailableQuantity.Should().Be(int.MaxValue);
        ProductStock.Create(Guid.NewGuid(), -1).IsSuccess.Should().BeFalse();
        ProductStock.Create(Guid.Empty, 0).IsSuccess.Should().BeFalse();
        ReservationItem.Create(full.ProductId, 0).IsSuccess.Should().BeFalse();
        InventoryReservation.Create(Guid.Empty).IsSuccess.Should().BeFalse();
    }

    private static InventoryReservation NewReservation() => InventoryReservation.Create(Guid.NewGuid()).Value;

    private static ProductStock Stock(int quantity) => ProductStock.Create(Guid.NewGuid(), quantity).Value;

    private static ReservationItem Line(ProductStock stock, int quantity) => ReservationItem.Create(stock.ProductId, quantity).Value;

    private static Dictionary<Guid, ProductStock> Index(params ProductStock[] products) => products.ToDictionary(product => product.ProductId);
}
