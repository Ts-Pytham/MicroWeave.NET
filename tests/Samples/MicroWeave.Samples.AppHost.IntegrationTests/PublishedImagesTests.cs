using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.AppHost.IntegrationTests;

public sealed class PublishedImagesTests
{
    [Fact(Explicit = true)]
    public async Task DeployedImages_CompleteAnOrderThroughTheGateway()
    {
        var url = Environment.GetEnvironmentVariable("MICROWEAVE_IMAGE_GATEWAY");
        url.Should().NotBeNullOrWhiteSpace("the image smoke script starts the dependency containers");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        using var gateway = new HttpClient { BaseAddress = new Uri(url!) };
        using var health = await gateway.GetAsync("/health", token);
        health.StatusCode.Should().Be(HttpStatusCode.OK);

        var productId = Guid.NewGuid();
        using var stock = await gateway.PutAsJsonAsync($"/api/inventory/stock/{productId}", new { Quantity = 5 }, token);
        stock.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new
            {
                CustomerId = Guid.NewGuid(),
                Currency = "USD",
                Lines = new[] { new { ProductId = productId, Quantity = 2, UnitPrice = 5m } }
            })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        using var created = await gateway.SendAsync(request, token);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var location = created.Headers.Location;
        location.Should().NotBeNull();

        GetOrderResponse? order = null;
        using var interval = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        do
        {
            order = await gateway.GetFromJsonAsync<GetOrderResponse>(location, token);
            if (order?.Status is OrderStatus.Confirmed or OrderStatus.Rejected or OrderStatus.Cancelled)
            {
                break;
            }
        }
        while (await interval.WaitForNextTickAsync(token));

        order.Should().NotBeNull();
        order!.Status.Should().Be(OrderStatus.Confirmed);
        var availability = await gateway.GetFromJsonAsync<GetInventoryAvailabilityResponse>(
            $"/api/orders/availability/{productId}", token);
        availability.Should().Be(new GetInventoryAvailabilityResponse(productId, 3));
        var payment = await gateway.GetFromJsonAsync<GetPaymentResponse>($"/api/payments/{order.Id}", token);
        payment.Should().NotBeNull();
        payment!.Status.Should().Be(PaymentStatus.Completed);
        payment.ChargeReference.Should().Be($"sim-charge-{order.Id:N}");
    }
}
