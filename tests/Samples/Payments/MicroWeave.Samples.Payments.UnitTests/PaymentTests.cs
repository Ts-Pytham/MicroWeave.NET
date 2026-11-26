using FluentAssertions;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.UnitTests;

public sealed class PaymentTests
{
    [Fact]
    public void Create_RequiresAValidOrderAndAmount()
    {
        var orderId = Guid.NewGuid();

        Payment.Create(Guid.Empty, 7m, "USD").IsSuccess.Should().BeFalse();
        Payment.Create(orderId, 0m, "USD").IsSuccess.Should().BeFalse();
        Payment.Create(orderId, 0.001m, "USD").IsSuccess.Should().BeFalse();
        Payment.Create(orderId, decimal.MaxValue, "USD").IsSuccess.Should().BeFalse();
        Payment.Create(orderId, 7m, "usd").IsSuccess.Should().BeFalse();

        var payment = Payment.Create(orderId, 7m, "USD").Value;
        payment.OrderId.Should().Be(orderId);
        payment.Status.Should().Be(PaymentStatus.Pending);
        payment.ChargeReference.Should().BeNull();
    }

    [Fact]
    public void VerifyTerms_RejectsChangesToTheSamePaymentOperation()
    {
        var payment = NewPayment();

        payment.VerifyTerms(7.00m, "USD").IsSuccess.Should().BeTrue();
        (payment.VerifyTerms(8m, "USD").Error?.Code).Should().Be("payments.request.conflict");
        (payment.VerifyTerms(7m, "EUR").Error?.Code).Should().Be("payments.request.conflict");
        payment.Amount.Should().Be(7m);
        payment.Currency.Should().Be("USD");
    }

    [Fact]
    public void RecordCharge_KeepsTheFirstOutcomeOnDuplicateOrConflictingReplies()
    {
        var payment = NewPayment();

        payment.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        payment.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        payment.RecordCharge("charge-2").IsSuccess.Should().BeFalse();
        payment.RecordDecline("declined").IsSuccess.Should().BeFalse();
        payment.CancelWithoutCharge().IsSuccess.Should().BeFalse();

        payment.Status.Should().Be(PaymentStatus.Completed);
        payment.ChargeReference.Should().Be("charge-1");
        payment.RefundReference.Should().BeNull();
    }

    [Fact]
    public void RecordDecline_PreservesTheRejectionAndDisallowsAChargeOrRefund()
    {
        var payment = NewPayment();

        payment.RecordDecline("declined").IsSuccess.Should().BeTrue();
        payment.RecordDecline("declined").IsSuccess.Should().BeTrue();
        payment.RecordDecline("different").IsSuccess.Should().BeFalse();
        payment.CancelWithoutCharge().IsSuccess.Should().BeTrue();
        payment.RecordCharge("charge-1").IsSuccess.Should().BeFalse();
        payment.RecordRefund("refund-1").IsSuccess.Should().BeFalse();

        payment.Status.Should().Be(PaymentStatus.Declined);
        payment.DeclineCode.Should().Be("declined");
    }

    [Fact]
    public void CancelWithoutCharge_PreservesTheCancellationOnLateChargeReplies()
    {
        var payment = NewPayment();

        payment.CancelWithoutCharge().IsSuccess.Should().BeTrue();
        payment.CancelWithoutCharge().IsSuccess.Should().BeTrue();
        payment.RecordCharge("charge-1").IsSuccess.Should().BeFalse();
        payment.RecordRefund("refund-1").IsSuccess.Should().BeFalse();

        payment.Status.Should().Be(PaymentStatus.Cancelled);
        payment.ChargeReference.Should().BeNull();
    }

    [Fact]
    public void RecordRefund_RequiresAChargeAndSupportsReplayingThatRefund()
    {
        var payment = NewPayment();

        payment.RecordRefund("refund-1").IsSuccess.Should().BeFalse();
        payment.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        payment.RecordRefund("refund-1").IsSuccess.Should().BeTrue();
        payment.RecordRefund("refund-1").IsSuccess.Should().BeTrue();
        payment.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        payment.RecordRefund("refund-2").IsSuccess.Should().BeFalse();
        payment.RecordCharge("charge-2").IsSuccess.Should().BeFalse();

        payment.Status.Should().Be(PaymentStatus.Refunded);
        payment.ChargeReference.Should().Be("charge-1");
        payment.RefundReference.Should().Be("refund-1");
    }

    [Fact]
    public void RecordOutcomes_RejectsBlankReferencesAndReasons()
    {
        var payment = NewPayment();

        payment.RecordCharge(" ").IsSuccess.Should().BeFalse();
        payment.RecordDecline("").IsSuccess.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Pending);
        payment.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        payment.RecordRefund(" ").IsSuccess.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Completed);
    }

    private static Payment NewPayment() => Payment.Create(Guid.NewGuid(), 7m, "USD").Value;
}
