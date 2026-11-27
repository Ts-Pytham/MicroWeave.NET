using System.Net.Http.Json;
using FluentAssertions;
using MicroWeave.Samples.Contracts;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Domain;
using MicroWeave.Samples.Testing;

namespace MicroWeave.Samples.Payments.IntegrationTests;

public sealed class PaymentDeliveryTests(PaymentsApiFixture fixture) : IClassFixture<PaymentsApiFixture>
{
    [Fact]
    public async Task CompensationBeforeProcessingPreventsLateAndDuplicateCharges()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        var cancellationToken = deadline.Token;
        var order = Guid.NewGuid();
        await using var compensations = new BrokerProbe<PaymentCompensationEvaluatedV1>(fixture.BrokerConnectionString);
        await using var outcomes = new BrokerProbe<PaymentProcessingEvaluatedV1>(fixture.BrokerConnectionString);
        await compensations.StartAsync(cancellationToken);
        await outcomes.StartAsync(cancellationToken);

        await compensations.SendAsync(WorkflowQueues.CompensatePayment, new CompensatePaymentV1(order, 10m, "USD"),
            Guid.NewGuid(), order, cancellationToken);
        (await compensations.ReceiveAsync(cancellationToken)).Message.Compensated.Should().BeTrue();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await outcomes.SendAsync(WorkflowQueues.ProcessPayment, new ProcessPaymentV1(order, 10m, "USD"),
                Guid.NewGuid(), order, cancellationToken);
            (await outcomes.ReceiveAsync(cancellationToken)).Message
                .Should().Be(new PaymentProcessingEvaluatedV1(order, false, "payments.not_charged"));
        }

        var payment = await fixture.Client.GetFromJsonAsync<GetPaymentResponse>($"/api/payments/{order}", cancellationToken);
        payment.Should().NotBeNull();
        payment!.Status.Should().Be(PaymentStatus.Cancelled);
        payment.ChargeReference.Should().BeNull();
        payment.RefundReference.Should().BeNull();
    }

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
