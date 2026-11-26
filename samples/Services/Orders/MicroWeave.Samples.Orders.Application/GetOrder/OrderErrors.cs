using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Application.GetOrder;

internal static class OrderErrors
{
    internal static readonly Error NotFound = new("orders.not_found", "Order was not found.", ErrorKind.NotFound);
}
