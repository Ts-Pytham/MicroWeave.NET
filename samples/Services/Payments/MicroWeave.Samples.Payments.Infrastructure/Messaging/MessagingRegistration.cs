using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Contracts;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Infrastructure.Persistence;
using MicroWeave.Samples.Payments.Infrastructure.Providers;
using MicroWeave.Samples.Payments.Infrastructure.Workflows;

namespace MicroWeave.Samples.Payments.Infrastructure.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddPaymentsMessaging(this IServiceCollection services)
    {
        services.TryAddSingleton<IPaymentProvider, SimulatedPaymentProvider>();
        services.AddScoped<PaymentWorkflow>();
        return services.AddPostgreSqlRabbitMqMessaging<PaymentsDbContext>(bus =>
        {
            bus.AddConsumer<RegisterPaymentConsumer>().Endpoint(endpoint => endpoint.Name = "payments-register-v1");
            bus.AddConsumer<ProcessPaymentConsumer>().Endpoint(endpoint => endpoint.Name = WorkflowQueues.ProcessPayment);
            bus.AddConsumer<CompensatePaymentConsumer>().Endpoint(endpoint => endpoint.Name = WorkflowQueues.CompensatePayment);
        });
    }
}
