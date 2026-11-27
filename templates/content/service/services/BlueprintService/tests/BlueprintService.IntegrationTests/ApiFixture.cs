using BlueprintService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace BlueprintService.IntegrationTests;

public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17.12").Build();
    private readonly RabbitMqContainer _broker = new RabbitMqBuilder("rabbitmq:4.4").Build();
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await Task.WhenAll(_database.StartAsync(deadline.Token), _broker.StartAsync(deadline.Token));
            var connection = _database.GetConnectionString();
            await using var context = new ServiceDbContext(new DbContextOptionsBuilder<ServiceDbContext>()
                .UseNpgsql(connection).Options);
            await context.Database.MigrateAsync(deadline.Token);
            Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Database"] = connection,
                        ["ConnectionStrings:RabbitMq"] = _broker.GetConnectionString()
                    })));
            Client = Factory.CreateClient();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        try
        {
            if (Factory is not null)
            {
                await Factory.DisposeAsync();
            }
        }
        finally
        {
            await Task.WhenAll(_broker.DisposeAsync().AsTask(), _database.DisposeAsync().AsTask());
        }
    }
}
