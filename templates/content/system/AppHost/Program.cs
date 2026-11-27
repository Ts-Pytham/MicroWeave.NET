using System.Text.RegularExpressions;
using Aspire.Hosting;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "services.json"), optional: false);
var postgres = builder.AddPostgres("postgres").WithImageTag("17.12");
var broker = builder.AddRabbitMQ("rabbitmq");
var gateway = builder.AddDotnetProject("gateway", "../Gateway/BlueprintSystem.Gateway.csproj")
    .WithHttpEndpoint().WithHttpHealthCheck("/health").WithExternalHttpEndpoints();

foreach (var module in builder.Configuration.GetSection("Modules").GetChildren())
{
    var name = module["Project"] ?? throw new InvalidOperationException("Set the project name of each module.");
    var key = module["Resource"] ?? throw new InvalidOperationException("Set the resource name of each module.");
    if (!Regex.IsMatch(name, @"^[A-Za-z][A-Za-z0-9]*(\.[A-Za-z][A-Za-z0-9]*)*$") ||
        !Regex.IsMatch(key, @"^[a-z][a-z0-9-]{0,39}$"))
    {
        throw new InvalidOperationException("Module project and resource names must use the documented format.");
    }

    var project = $"../services/{name}/{name}.Api/{name}.Api.csproj";
    var database = postgres.AddDatabase($"{key}-db", key.Replace('-', '_'));
    var migration = builder.AddDotnetProject($"{key}-migrations", project).WithReference(database, "Database")
        .WaitFor(database).WithArgs("--migrate-only=true");
    var api = builder.AddDotnetProject(key, project).WithReference(database, "Database").WithReference(broker)
        .WaitForCompletion(migration).WithHttpEndpoint().WithHttpHealthCheck("/health");
    gateway.WithReference(api).WaitFor(api);
}

builder.Build().Run();
