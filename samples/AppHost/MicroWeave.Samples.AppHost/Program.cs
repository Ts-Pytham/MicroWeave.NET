using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);
var postgres = builder.AddPostgres("postgres").WithImageTag("17.12");
var rabbitMq = builder.AddRabbitMQ("rabbitmq");

AddService("Orders", postgres.AddDatabase("orders-db", "microweave_orders"));
AddService("Inventory", postgres.AddDatabase("inventory-db", "microweave_inventory"));
AddService("Payments", postgres.AddDatabase("payments-db", "microweave_payments"));

builder.Build().Run();

void AddService(string service, IResourceBuilder<PostgresDatabaseResource> database)
{
    var name = service.ToLowerInvariant();
    var project = $"../../Services/{service}/MicroWeave.Samples.{service}.Api/MicroWeave.Samples.{service}.Api.csproj";
    var migration = builder.AddDotnetProject($"{name}-migrations", project)
        .WithReference(database, connectionName: service)
        .WaitFor(database)
        .WithArgs("--migrate-only=true");

    builder.AddDotnetProject(name, project)
        .WithReference(database, connectionName: service)
        .WithReference(rabbitMq)
        .WaitForCompletion(migration)
        .WithHttpEndpoint()
        .WithHttpHealthCheck("/health");
}

public partial class Program
{
}
