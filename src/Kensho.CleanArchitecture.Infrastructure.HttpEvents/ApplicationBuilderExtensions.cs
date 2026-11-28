using Kensho.CleanArchitecture.Infrastructure.HttpEvents.Events;
using Microsoft.AspNetCore.Builder;

namespace Kensho.CleanArchitecture.Infrastructure.HttpEvents;

/// <summary>
/// Configures HTTP domain event dispatching in the application pipeline.
/// </summary>
public static class ApplicationBuilderExtensions
{
    /// <summary>
    /// Dispatches queued domain events after the downstream request pipeline completes successfully.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The application builder.</returns>
    public static IApplicationBuilder UseHttpDomainEvents(this IApplicationBuilder app) =>
        app.UseMiddleware<HttpDomainEventsMiddleware>();
}
