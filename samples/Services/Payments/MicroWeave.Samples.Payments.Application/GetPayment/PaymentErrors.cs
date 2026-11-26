using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Payments.Application.GetPayment;

internal static class PaymentErrors
{
    internal static readonly Error NotFound = new("payments.not_found", "Payment was not found.", ErrorKind.NotFound);
}
