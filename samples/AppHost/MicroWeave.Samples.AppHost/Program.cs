using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;

var builder = DistributedApplication.CreateBuilder(args);
var postgres = builder.AddPostgres("postgres").WithImageTag("17.12");
var rabbitMq = builder.AddRabbitMQ("rabbitmq");

var inventoryDb = postgres.AddDatabase("inventory-db", "microweave_inventory");
var inventoryMigration = AddMigration("Inventory", inventoryDb);
var inventory = AddApi("Inventory", "inventory", inventoryDb, inventoryMigration);
var inventoryReplica = AddApi("Inventory", "inventory-replica", inventoryDb, inventoryMigration);
var orders = AddService("Orders", postgres.AddDatabase("orders-db", "microweave_orders"))
    .WithReference(inventory);
var payments = AddService("Payments", postgres.AddDatabase("payments-db", "microweave_payments"));

builder.AddDotnetProject("gateway", "../../Gateway/MicroWeave.Samples.Gateway/MicroWeave.Samples.Gateway.csproj")
    .WithHttpEndpoint()
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints()
    .WithReference(orders).WaitFor(orders)
    .WithReference(inventory).WaitFor(inventory)
    .WithReference(inventoryReplica).WaitFor(inventoryReplica)
    .WithReference(payments).WaitFor(payments);

builder.Build().Run();

IResourceBuilder<DotnetProjectResource> AddService(string service, IResourceBuilder<PostgresDatabaseResource> database) =>
    AddApi(service, service.ToLowerInvariant(), database, AddMigration(service, database));

IResourceBuilder<DotnetProjectResource> AddMigration(string service, IResourceBuilder<PostgresDatabaseResource> database) =>
    builder.AddDotnetProject($"{service.ToLowerInvariant()}-migrations", ProjectPath(service))
        .WithReference(database, connectionName: service)
        .WaitFor(database)
        .WithArgs("--migrate-only=true");

IResourceBuilder<DotnetProjectResource> AddApi(string service, string name,
    IResourceBuilder<PostgresDatabaseResource> database, IResourceBuilder<DotnetProjectResource> migration)
{
    return builder.AddDotnetProject(name, ProjectPath(service))
        .WithReference(database, connectionName: service)
        .WithReference(rabbitMq)
        .WaitForCompletion(migration)
        .WithHttpEndpoint()
        .WithHttpHealthCheck("/health");
}

static string ProjectPath(string service) =>
    $"../../Services/{service}/MicroWeave.Samples.{service}.Api/MicroWeave.Samples.{service}.Api.csproj";

public partial class Program
{
}
