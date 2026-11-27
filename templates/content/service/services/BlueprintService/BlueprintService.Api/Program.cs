using BlueprintService.Api;
using BlueprintService.Application;
using BlueprintService.Application.GetEntry;
using BlueprintService.Application.PutEntry;
using BlueprintService.Infrastructure;
using BlueprintService.Infrastructure.Persistence;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using Microsoft.EntityFrameworkCore;
using MicroWeave.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<DatabaseReadiness>("postgres", tags: [ServiceDefaultsExtensions.ReadinessTag],
    timeout: TimeSpan.FromSeconds(5));

await using var app = builder.Build();
if (app.Configuration.GetValue<bool>("migrate-only"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<ServiceDbContext>().Database.MigrateAsync(app.Lifetime.ApplicationStopping);
    return;
}

app.UseExceptionHandler();
app.MapServiceHealth();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var entries = app.MapGroup("/api/blueprint-service/entries");
entries.MapPut("/{id:guid}", async (Guid id, PutEntryBody body, IUseCase<PutEntryRequest, Result> useCase,
    CancellationToken cancellationToken) =>
{
    var result = await useCase.ExecuteAsync(new PutEntryRequest(id, body.Value), cancellationToken);
    return result.IsSuccess ? Results.NoContent() : ToProblem(result.Error);
});
entries.MapGet("/{id:guid}", async (Guid id, IUseCase<GetEntryRequest, Result<GetEntryResponse>> useCase,
    CancellationToken cancellationToken) =>
{
    var result = await useCase.ExecuteAsync(new GetEntryRequest(id), cancellationToken);
    return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
});
await app.RunAsync();

static IResult ToProblem(Error error) => Results.Problem(error.Message, statusCode: error.Kind switch
{
    ErrorKind.NotFound => StatusCodes.Status404NotFound,
    ErrorKind.Conflict => StatusCodes.Status409Conflict,
    _ => StatusCodes.Status400BadRequest
}, extensions: new Dictionary<string, object?> { ["code"] = error.Code });

public partial class Program
{
}
