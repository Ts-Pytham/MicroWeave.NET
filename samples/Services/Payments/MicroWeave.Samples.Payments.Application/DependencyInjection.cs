using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;
using MicroWeave.Samples.Payments.Application.RegisterPayment;

namespace MicroWeave.Samples.Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services)
    {
        services.AddScoped<IValidator<RecordPaymentOutcomeRequest>, RecordPaymentOutcomeRequestValidator>();
        services.AddScoped<IUseCase<RegisterPaymentRequest, Result>, RegisterPaymentUseCase>();
        services.AddScoped<IUseCase<GetPaymentRequest, Result<GetPaymentResponse>>, GetPaymentUseCase>();
        services.AddScoped<IUseCase<RecordPaymentOutcomeRequest, Result>, RecordPaymentOutcomeUseCase>();
        return services;
    }
}
