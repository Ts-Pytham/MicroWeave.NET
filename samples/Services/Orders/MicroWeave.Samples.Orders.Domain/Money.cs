using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Domain;

public sealed record Money
{
    public const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    private Money()
    {
    }

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = null!;

    public static Result<Money> Create(decimal amount, string currency)
    {
        if (amount <= 0 || amount > MaximumAmount || decimal.Round(amount, 2) != amount)
        {
            return Result<Money>.Failure(new Error("orders.money.amount", "The amount must be positive, in range, and have at most two decimal places.", ErrorKind.Validation));
        }

        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
        {
            return Result<Money>.Failure(new Error("orders.money.currency", "The currency must be three uppercase ASCII letters.", ErrorKind.Validation));
        }

        return Result<Money>.Success(new Money(amount, currency));
    }
}
