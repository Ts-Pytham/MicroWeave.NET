using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Hosting;
using MicroWeave.Samples.Http;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;
using MicroWeave.Samples.Payments.Application.RegisterPayment;
using MicroWeave.Samples.Payments.Infrastructure;
using MicroWeave.Samples.Payments.Infrastructure.Messaging;
using MicroWeave.Samples.Payments.Infrastructure.Persistence;
using MicroWeave.Samples.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddPostgreSqlReadiness<PaymentsDbContext>();
builder.Services.AddPaymentsApplication();
builder.Services.AddPaymentsPersistence();
builder.Services.AddPaymentsMessaging();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

await using var app = builder.Build();
if (await app.RunMigrationsIfRequestedAsync<PaymentsDbContext>())
{
    return;
}

app.MapServiceHealth();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var payments = app.MapGroup("/api/payments");

payments.MapPut("/{orderId:guid}", async (
    Guid orderId, RegisterPaymentBody body, IUseCase<RegisterPaymentRequest, Result> register, CancellationToken cancellationToken) =>
{
    var result = await register.ExecuteAsync(new RegisterPaymentRequest(orderId, body.Amount, body.Currency), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();
}).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status409Conflict);

payments.MapGet("/{orderId:guid}", async (
    Guid orderId, IUseCase<GetPaymentRequest, Result<GetPaymentResponse>> get, CancellationToken cancellationToken) =>
{
    var result = await get.ExecuteAsync(new GetPaymentRequest(orderId), cancellationToken);
    return result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();
}).Produces<GetPaymentResponse>().ProducesProblem(StatusCodes.Status404NotFound);

payments.MapPut("/{orderId:guid}/outcome", async (
    Guid orderId, PaymentOutcomeBody body, IUseCase<RecordPaymentOutcomeRequest, Result> record, CancellationToken cancellationToken) =>
{
    var result = await record.ExecuteAsync(new RecordPaymentOutcomeRequest(orderId, body.Outcome, body.Reference), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();
}).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

await app.RunAsync();

public partial class Program
{
}
