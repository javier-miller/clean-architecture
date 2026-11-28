using Kensho.CleanArchitecture.Application.Events;
using Kensho.CleanArchitecture.Domain.Events;
using Kensho.CleanArchitecture.Infrastructure.MediatR.Events;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kensho.CleanArchitecture.Infrastructure.MediatR;

/// <summary>
/// Dependency Injection
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds MediatR-based domain event dispatching.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns></returns>
    public static IServiceCollection AddMediatRDomainEvents(this IServiceCollection services)
    {
        services.TryAddScoped<IDomainEventsManager, ScopedDomainEventsManager>();
        services.TryAddScoped<IDomainEventsDispatcher, MediatRDomainEventsDispatcher>();

        return services;
    }

    /// <summary>
    /// Adds MediatR and MediatR-based domain event dispatching.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The MediatR configuration.</param>
    /// <returns></returns>
    public static IServiceCollection AddMediatRDomainEvents(
        this IServiceCollection services,
        Action<MediatRServiceConfiguration> configuration)
    {
        services.AddMediatR(configuration);

        return services.AddMediatRDomainEvents();
    }
}
