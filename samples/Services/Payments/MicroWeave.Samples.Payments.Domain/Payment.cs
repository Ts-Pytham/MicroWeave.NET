using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Payments.Domain;

public sealed class Payment
{
    private const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    private Payment(Guid orderId, decimal amount, string currency)
    {
        OrderId = orderId;
        Amount = amount;
        Currency = currency;
    }

    public Guid OrderId { get; }

    public decimal Amount { get; }

    public string Currency { get; }

    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;

    public string? ChargeReference { get; private set; }

    public string? RefundReference { get; private set; }

    public string? DeclineCode { get; private set; }

    public static Result<Payment> Create(Guid orderId, decimal amount, string currency)
    {
        if (orderId == Guid.Empty || amount <= 0 || amount > MaximumAmount || decimal.Round(amount, 2) != amount ||
            currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
        {
            var error = new Error("payments.request.invalid", "A payment requires an order ID, a positive amount in range with at most two decimal places, and a currency of three uppercase ASCII letters.", ErrorKind.Validation);
            return Result<Payment>.Failure(error);
        }

        return Result<Payment>.Success(new Payment(orderId, amount, currency));
    }

    public Result VerifyTerms(decimal amount, string currency)
    {
        if (Amount != amount || Currency != currency)
        {
            return Result.Failure(new Error("payments.request.conflict", "This order already has a payment with different terms.", ErrorKind.Conflict));
        }

        return Result.Success();
    }

    public Result RecordCharge(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return InvalidValue("payments.charge.reference", "A successful charge requires a provider reference.");
        }

        if (Status != PaymentStatus.Pending)
        {
            return ChargeReference == reference ? Result.Success() : InvalidTransition(PaymentStatus.Completed);
        }

        ChargeReference = reference;
        Status = PaymentStatus.Completed;
        return Result.Success();
    }

    public Result RecordDecline(string reasonCode)
    {
        if (string.IsNullOrWhiteSpace(reasonCode))
        {
            return InvalidValue("payments.decline.reason", "A declined payment requires a reason code.");
        }

        if (Status != PaymentStatus.Pending)
        {
            return DeclineCode == reasonCode ? Result.Success() : InvalidTransition(PaymentStatus.Declined);
        }

        DeclineCode = reasonCode;
        Status = PaymentStatus.Declined;
        return Result.Success();
    }

    public Result CancelWithoutCharge()
    {
        if (Status is PaymentStatus.Cancelled or PaymentStatus.Declined)
        {
            return Result.Success();
        }

        if (Status != PaymentStatus.Pending)
        {
            return InvalidTransition(PaymentStatus.Cancelled);
        }

        Status = PaymentStatus.Cancelled;
        return Result.Success();
    }

    public Result RecordRefund(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return InvalidValue("payments.refund.reference", "A refund requires a provider reference.");
        }

        if (Status != PaymentStatus.Completed)
        {
            return RefundReference == reference ? Result.Success() : InvalidTransition(PaymentStatus.Refunded);
        }

        RefundReference = reference;
        Status = PaymentStatus.Refunded;
        return Result.Success();
    }

    private Result InvalidTransition(PaymentStatus next) =>
        Result.Failure(new Error("payments.transition.conflict", $"Payment cannot move from {Status} to {next} with the supplied outcome.", ErrorKind.Conflict));

    private static Result InvalidValue(string code, string message) =>
        Result.Failure(new Error(code, message, ErrorKind.Validation));
}
