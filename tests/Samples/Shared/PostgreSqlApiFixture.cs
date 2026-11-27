using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace MicroWeave.Samples.Testing;

public abstract class PostgreSqlApiFixture<TContext>(string connectionName) : IAsyncLifetime where TContext : DbContext
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17.12").Build();
    private readonly RabbitMqContainer _broker = new RabbitMqBuilder("rabbitmq:4.4").Build();
    private WebApplicationFactory<Program>? _factory;

    public HttpClient Client { get; private set; } = null!;

    public IServiceProvider Services => (_factory ?? throw new InvalidOperationException("The fixture has not started.")).Services;

    public string ConnectionString => _database.GetConnectionString();
    public string BrokerConnectionString => _broker.GetConnectionString();

    public Task StopBrokerAsync(CancellationToken cancellationToken) => _broker.StopAsync(cancellationToken);
    public Task StartBrokerAsync(CancellationToken cancellationToken) => _broker.StartAsync(cancellationToken);

    public async ValueTask InitializeAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            await Task.WhenAll(_database.StartAsync(deadline.Token), _broker.StartAsync(deadline.Token));
            var services = new ServiceCollection().AddDbContext<TContext>(options => options.UseNpgsql(ConnectionString));
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();
            await context.Database.MigrateAsync(deadline.Token);
            StartApi();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task StopApiAsync()
    {
        Client.Dispose();
        await _factory!.DisposeAsync();
        _factory = null;
    }

    public void StartApi()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"ConnectionStrings:{connectionName}"] = ConnectionString,
                    ["ConnectionStrings:rabbitmq"] = BrokerConnectionString
                })));
        Client = _factory.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            Client?.Dispose();
            if (_factory is not null)
            {
                await _factory.DisposeAsync();
            }
        }
        finally
        {
            await Task.WhenAll(_database.DisposeAsync().AsTask(), _broker.DisposeAsync().AsTask());
        }
    }
}
