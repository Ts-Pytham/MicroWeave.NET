using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Domain;
using MicroWeave.Samples.Payments.Infrastructure.Persistence;

namespace MicroWeave.Samples.Payments.Infrastructure.Workflows;

internal sealed class PaymentWorkflow(PaymentsDbContext database, IPaymentProvider provider, ILogger<PaymentWorkflow> logger)
{
    public async Task<Result> ProcessAsync(Guid orderId, decimal amount, string currency, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(orderId, amount, currency, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error);
        }

        var payment = loaded.Value;
        if (payment.Status == PaymentStatus.Pending)
        {
            var reference = await ChargeAsync(payment, cancellationToken);
            if (reference is not null)
            {
                return payment.RecordCharge(reference);
            }

            return payment.RecordDecline("simulated_decline").IsSuccess
                ? Declined()
                : throw new InvalidOperationException("Could not record a simulated decline.");
        }

        return payment.Status switch
        {
            PaymentStatus.Completed => Result.Success(),
            PaymentStatus.Declined => Declined(),
            _ => Result.Failure(new Error("payments.not_charged", "The payment is closed without an active charge.", ErrorKind.Conflict))
        };
    }

    public async Task<Result> CompensateAsync(Guid orderId, decimal amount, string currency, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(orderId, amount, currency, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error);
        }

        var payment = loaded.Value;
        if (payment.Status == PaymentStatus.Completed)
        {
            var refund = await provider.RefundAsync(new ProviderRefundRequest(orderId, payment.ChargeReference!), cancellationToken);
            return payment.RecordRefund(refund.RefundReference);
        }

        return payment.Status == PaymentStatus.Refunded ? Result.Success() : payment.CancelWithoutCharge();
    }

    private async Task<Result<Payment>> LoadAsync(Guid id, decimal amount, string currency, CancellationToken cancellationToken)
    {
        var lockKey = BinaryPrimitives.ReadInt64LittleEndian(id.ToByteArray());
        await database.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", cancellationToken);
        var payment = await database.Payments.SingleOrDefaultAsync(candidate => candidate.OrderId == id, cancellationToken);
        if (payment is not null)
        {
            var terms = payment.VerifyTerms(amount, currency);
            return terms.IsSuccess ? Result<Payment>.Success(payment) : Result<Payment>.Failure(terms.Error);
        }

        var created = Payment.Create(id, amount, currency);
        if (created.IsSuccess)
        {
            database.Payments.Add(created.Value);
        }

        return created;
    }

    private async Task<string?> ChargeAsync(Payment payment, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var request = new ProviderChargeRequest(payment.OrderId, payment.Amount, payment.Currency, attempt);
                var response = await provider.ChargeAsync(request, cancellationToken);
                return response.ChargeReference;
            }
            catch (TimeoutException exception) when (attempt < 3)
            {
                logger.LogWarning(exception, "Retrying payment for {OrderId} after attempt {Attempt}", payment.OrderId, attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), cancellationToken);
            }
        }
    }

    private static Result Declined() =>
        Result.Failure(new Error("payments.declined", "The payment provider declined the charge.", ErrorKind.Conflict));
}
