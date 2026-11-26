using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Inventory.Application.RegisterStock;
using MicroWeave.Samples.Inventory.Application.ReleaseInventory;
using MicroWeave.Samples.Inventory.Application.ReserveInventory;

namespace MicroWeave.Samples.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryApplication(this IServiceCollection services)
    {
        services.AddScoped<IValidator<ReserveInventoryRequest>, ReserveInventoryRequestValidator>();
        services.AddScoped<IUseCase<RegisterStockRequest, Result>, RegisterStockUseCase>();
        services.AddScoped<IUseCase<GetStockRequest, Result<GetStockResponse>>, GetStockUseCase>();
        services.AddScoped<IUseCase<ReserveInventoryRequest, Result>, ReserveInventoryUseCase>();
        services.AddScoped<IUseCase<ReleaseInventoryRequest, Result>, ReleaseInventoryUseCase>();
        return services;
    }
}
