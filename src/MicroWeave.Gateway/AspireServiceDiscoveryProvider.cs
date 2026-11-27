using Microsoft.Extensions.Configuration;
using Ocelot.ServiceDiscovery.Providers;
using Ocelot.Values;

namespace MicroWeave.Gateway;

public sealed class AspireServiceDiscoveryProvider(IConfiguration configuration, string serviceName)
    : IServiceDiscoveryProvider
{
    public Task<List<Service>> GetAsync() => Task.FromResult(ReadServices(configuration, serviceName));

    public static List<Service> ReadServices(IConfiguration configuration, string serviceName)
    {
        var configured = configuration.GetSection($"Gateway:Services:{serviceName}").Get<string[]>();
        var resources = configured is { Length: > 0 } ? configured : [serviceName];
        return resources
            .SelectMany(resource => configuration.GetSection($"services:{resource}:http").GetChildren())
            .Select(endpoint => Uri.TryCreate(endpoint.Value, UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttp && uri.UserInfo.Length == 0 && uri.PathAndQuery == "/" &&
                uri.Fragment.Length == 0 ? uri : null)
            .OfType<Uri>()
            .Distinct()
            .Select(uri => new Service(serviceName, new ServiceHostAndPort(uri.Host, uri.Port, uri.Scheme),
                uri.Authority, string.Empty, []))
            .ToList();
    }
}
