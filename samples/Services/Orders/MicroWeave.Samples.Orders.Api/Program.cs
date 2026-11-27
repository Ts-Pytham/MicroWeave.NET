using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Hosting;
using MicroWeave.Samples.ServiceDefaults;
using MicroWeave.Samples.Http;
using MicroWeave.Samples.Orders.Application;
using MicroWeave.Samples.Orders.Infrastructure;
using MicroWeave.Samples.Orders.Application.CancelOrder;
using MicroWeave.Samples.Orders.Application.CreateOrder;
using MicroWeave.Samples.Orders.Application.GetOrder;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddPostgreSqlReadiness<OrdersDbContext>();
builder.Services.AddOrdersApplication();
builder.Services.AddOrdersPersistence();
builder.Services.AddOrdersMessaging();
builder.Services.Configure<OrderWorkflowOptions>(builder.Configuration.GetSection("OrderWorkflow"));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

await using var app = builder.Build();
if (await app.RunMigrationsIfRequestedAsync<OrdersDbContext>())
{
    return;
}

app.MapServiceHealth();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var orders = app.MapGroup("/api/orders");

orders.MapPost("", async (
    CreateOrderBody body,
    HttpRequest http,
    IUseCase<CreateOrderRequest, Result<CreateOrderResponse>> create,
    CancellationToken cancellationToken) =>
{
    var requestKey = http.Headers["Idempotency-Key"];
    var request = new CreateOrderRequest(body.CustomerId, body.Currency, body.Lines,
        requestKey.Count == 1 ? requestKey.ToString() : "");
    var result = await create.ExecuteAsync(request, cancellationToken);
    return result.IsSuccess
        ? Results.Created($"/api/orders/{result.Value.Id}", new OrderCreatedResponse(result.Value.Id))
        : result.Error.ToProblem();
}).Produces<OrderCreatedResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status409Conflict);

orders.MapGet("/{id:guid}", async (
    Guid id, IUseCase<GetOrderRequest, Result<GetOrderResponse>> get, CancellationToken cancellationToken) =>
{
    var result = await get.ExecuteAsync(new GetOrderRequest(id), cancellationToken);
    return result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();
}).Produces<GetOrderResponse>().ProducesProblem(StatusCodes.Status404NotFound);

orders.MapPost("/{id:guid}/cancellation", async (
    Guid id, IUseCase<CancelOrderRequest, Result> cancel, CancellationToken cancellationToken) =>
{
    var result = await cancel.ExecuteAsync(new CancelOrderRequest(id), cancellationToken);
    return result.IsSuccess ? Results.Accepted($"/api/orders/{id}") : result.Error.ToProblem();
}).Produces(StatusCodes.Status202Accepted).ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

await app.RunAsync();

public partial class Program
{
}
