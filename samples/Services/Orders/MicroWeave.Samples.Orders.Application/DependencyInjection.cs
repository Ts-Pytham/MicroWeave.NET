using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Orders.Application.CancelOrder;
using MicroWeave.Samples.Orders.Application.CreateOrder;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

namespace MicroWeave.Samples.Orders.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersApplication(this IServiceCollection services)
    {
        services.AddScoped<IValidator<CreateOrderRequest>, CreateOrderRequestValidator>();
        services.AddScoped<IUseCase<CreateOrderRequest, Result<CreateOrderResponse>>, CreateOrderUseCase>();
        services.AddScoped<IUseCase<GetOrderRequest, Result<GetOrderResponse>>, GetOrderUseCase>();
        services.AddScoped<IUseCase<CancelOrderRequest, Result>, CancelOrderUseCase>();
        services.AddScoped<IUseCase<GetInventoryAvailabilityRequest, Result<GetInventoryAvailabilityResponse>>, GetInventoryAvailabilityUseCase>();
        return services;
    }
}
