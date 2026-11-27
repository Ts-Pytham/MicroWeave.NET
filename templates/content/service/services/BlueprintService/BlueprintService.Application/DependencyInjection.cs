using BlueprintService.Application.GetEntry;
using BlueprintService.Application.PutEntry;
using FluentValidation;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using Microsoft.Extensions.DependencyInjection;

namespace BlueprintService.Application;

public static class DependencyInjection
{
    public static void AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IValidator<PutEntryRequest>, PutEntryRequestValidator>();
        services.AddScoped<IUseCase<PutEntryRequest, Result>, PutEntryUseCase>();
        services.AddScoped<IUseCase<GetEntryRequest, Result<GetEntryResponse>>, GetEntryUseCase>();
    }
}
