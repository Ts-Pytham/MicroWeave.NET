using System.Net.Http.Json;
using FluentAssertions;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Domain;
using MicroWeave.Samples.Testing;

namespace MicroWeave.Samples.Payments.IntegrationTests;

public sealed class PaymentDeliveryTests(PaymentsApiFixture fixture) : IClassFixture<PaymentsApiFixture>
{
    [Fact]
    public async Task RegisterPaymentPersistsTermsAndPublishesTheResult()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        var cancellationToken = deadline.Token;
        await using var events = new BrokerProbe<PaymentRegistrationEvaluatedV1>(fixture.BrokerConnectionString);
        await events.StartAsync(cancellationToken);
        var order = Guid.NewGuid();
        var command = new RegisterPaymentV1(order, 12.5m, "USD");

        await events.SendAsync("payments-register-v1", command, Guid.NewGuid(), order, cancellationToken);
        var (message, correlationId) = await events.ReceiveAsync(cancellationToken);
        message.Should().Be(new PaymentRegistrationEvaluatedV1(order, true, null));
        correlationId.Should().Be(order);

        var payment = await fixture.Client.GetFromJsonAsync<GetPaymentResponse>($"/api/payments/{order}", cancellationToken);
        payment.Should().NotBeNull();
        payment!.Amount.Should().Be(12.5m);
        payment.Currency.Should().Be("USD");
        payment.Status.Should().Be(PaymentStatus.Pending);
    }
}
