using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Messaging.MassTransit;

namespace MicroWeave.Samples.Payments.Infrastructure;

public static class MessagingRegistration
{
    public static IServiceCollection AddPaymentsMessaging(this IServiceCollection services) =>
        services.AddPostgreSqlRabbitMqMessaging<PaymentsDbContext>(bus =>
            bus.AddConsumer<RegisterPaymentConsumer>().Endpoint(endpoint => endpoint.Name = "payments-register-v1"));
}
