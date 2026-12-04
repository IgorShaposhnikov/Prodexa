using Microsoft.Extensions.DependencyInjection;
using Prodexa.Objects.Services;

namespace Prodexa.Objects;

/// <summary>
/// Registers industry-independent object queries with the application.
/// </summary>
public sealed class ModuleInitializer
{
    /// <summary>
    /// Adds object catalog, relationship and parameter history queries.
    /// </summary>
    public void AddServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ObjectQueryService>();
        services.AddScoped<ObjectGraphService>();
    }
}
