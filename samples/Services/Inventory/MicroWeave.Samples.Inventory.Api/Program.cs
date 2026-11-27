using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Hosting;
using MicroWeave.Samples.Http;
using MicroWeave.Samples.Inventory.Application;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Inventory.Application.RegisterStock;
using MicroWeave.Samples.Inventory.Application.ReleaseInventory;
using MicroWeave.Samples.Inventory.Application.ReserveInventory;
using MicroWeave.Samples.Inventory.Infrastructure;
using MicroWeave.Samples.Inventory.Infrastructure.Messaging;
using MicroWeave.Samples.Inventory.Infrastructure.Persistence;
using MicroWeave.Samples.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddPostgreSqlReadiness<InventoryDbContext>();
builder.Services.AddInventoryApplication();
builder.Services.AddInventoryPersistence();
builder.Services.AddInventoryMessaging();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

await using var app = builder.Build();
if (await app.RunMigrationsIfRequestedAsync<InventoryDbContext>())
{
    return;
}

app.MapServiceHealth();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var inventory = app.MapGroup("/api/inventory");
var stockReadInstance = app.Configuration.GetValue("Inventory:IncludeInstanceHeader", app.Environment.IsDevelopment())
    ? Guid.NewGuid().ToString("N")
    : null;

inventory.MapPut("/stock/{productId:guid}", async (
    Guid productId, RegisterStockBody body, IUseCase<RegisterStockRequest, Result> register, CancellationToken cancellationToken) =>
{
    var result = await register.ExecuteAsync(new RegisterStockRequest(productId, body.Quantity), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();
}).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status409Conflict);

inventory.MapGet("/stock/{productId:guid}", async (
    Guid productId, HttpContext context, IUseCase<GetStockRequest, Result<GetStockResponse>> get,
    CancellationToken cancellationToken) =>
{
    if (stockReadInstance is not null)
    {
        context.Response.Headers["X-Inventory-Instance"] = stockReadInstance;
    }

    var result = await get.ExecuteAsync(new GetStockRequest(productId), cancellationToken);
    return result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();
}).Produces<GetStockResponse>().ProducesProblem(StatusCodes.Status404NotFound);

inventory.MapPut("/reservations/{orderId:guid}", async (
    Guid orderId, ReserveInventoryBody body, IUseCase<ReserveInventoryRequest, Result> reserve, CancellationToken cancellationToken) =>
{
    var result = await reserve.ExecuteAsync(new ReserveInventoryRequest(orderId, body.Items), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();
}).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
    .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

inventory.MapDelete("/reservations/{orderId:guid}", async (
    Guid orderId, IUseCase<ReleaseInventoryRequest, Result> release, CancellationToken cancellationToken) =>
{
    var result = await release.ExecuteAsync(new ReleaseInventoryRequest(orderId), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();
}).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

await app.RunAsync();

public partial class Program
{
}
