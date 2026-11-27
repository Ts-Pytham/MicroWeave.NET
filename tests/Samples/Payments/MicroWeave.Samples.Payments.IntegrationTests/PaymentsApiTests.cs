using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;
using MicroWeave.Samples.Payments.Domain;
using MicroWeave.Samples.Payments.Infrastructure;
using MicroWeave.Samples.Payments.Infrastructure.Persistence;
using MicroWeave.Samples.Testing;

namespace MicroWeave.Samples.Payments.IntegrationTests;

public sealed class PaymentsApiFixture() : PostgreSqlApiFixture<PaymentsDbContext>("Payments");

public sealed class PaymentsApiTests(PaymentsApiFixture fixture) : IClassFixture<PaymentsApiFixture>
{
    [Fact]
    public async Task Register_ConcurrentReplaysKeepTheOriginalTerms()
    {
        var order = Guid.NewGuid();
        var responses = await Task.WhenAll(RegisterAsync(order, 16m), RegisterAsync(order, 16m));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.NoContent);
        using var changed = await RegisterAsync(order, 20m);
        changed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await PaymentAsync(order)).Amount.Should().Be(16m);
    }

    [Fact]
    public async Task RecordOutcome_PersistsChargeAndRefundAndAcceptsIdenticalReplays()
    {
        var order = Guid.NewGuid();
        using var registered = await RegisterAsync(order, 16m);
        registered.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var charge = await RecordAsync(order, PaymentOutcome.Charged, "charge-1");
        using var repeatedCharge = await RecordAsync(order, PaymentOutcome.Charged, "charge-1");
        using var refund = await RecordAsync(order, PaymentOutcome.Refunded, "refund-1");
        using var repeatedRefund = await RecordAsync(order, PaymentOutcome.Refunded, "refund-1");
        using var conflictingRefund = await RecordAsync(order, PaymentOutcome.Refunded, "refund-2");

        charge.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repeatedCharge.StatusCode.Should().Be(HttpStatusCode.NoContent);
        refund.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repeatedRefund.StatusCode.Should().Be(HttpStatusCode.NoContent);
        conflictingRefund.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var payment = await PaymentAsync(order);
        payment.Status.Should().Be(PaymentStatus.Refunded);
        payment.ChargeReference.Should().Be("charge-1");
        payment.RefundReference.Should().Be("refund-1");
    }

    [Fact]
    public async Task ConcurrentOutcomes_RejectTheStaleWrite()
    {
        var order = Guid.NewGuid();
        using var registered = await RegisterAsync(order, 16m);
        registered.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using var scopeA = fixture.Services.CreateAsyncScope();
        await using var scopeB = fixture.Services.CreateAsyncScope();
        var storeA = scopeA.ServiceProvider.GetRequiredService<IPaymentStore>();
        var storeB = scopeB.ServiceProvider.GetRequiredService<IPaymentStore>();
        var cancellationToken = TestContext.Current.CancellationToken;
        var winner = (await storeA.FindAsync(order, cancellationToken))!;
        var stale = (await storeB.FindAsync(order, cancellationToken))!;

        winner.RecordCharge("charge-1").IsSuccess.Should().BeTrue();
        stale.RecordDecline("decline-1").IsSuccess.Should().BeTrue();
        (await storeA.SaveAsync(cancellationToken)).IsSuccess.Should().BeTrue();
        (await storeB.SaveAsync(cancellationToken)).Error!.Code.Should().Be("payments.version.conflict");

        (await PaymentAsync(order)).Status.Should().Be(PaymentStatus.Completed);
    }

    private Task<HttpResponseMessage> RegisterAsync(Guid order, decimal amount) =>
        fixture.Client.PutAsJsonAsync($"/api/payments/{order}", new RegisterPaymentBody(amount, "USD"), TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RecordAsync(Guid order, PaymentOutcome outcome, string? reference) =>
        fixture.Client.PutAsJsonAsync($"/api/payments/{order}/outcome", new PaymentOutcomeBody(outcome, reference), TestContext.Current.CancellationToken);

    private async Task<GetPaymentResponse> PaymentAsync(Guid order) =>
        (await fixture.Client.GetFromJsonAsync<GetPaymentResponse>($"/api/payments/{order}", TestContext.Current.CancellationToken))!;
}
