using Kensho.CleanArchitecture.Application.Events;
using Microsoft.AspNetCore.Http;

namespace Kensho.CleanArchitecture.Infrastructure.HttpEvents.Events;

/// <summary>
/// Dispatches queued domain events after the downstream request pipeline completes successfully.
/// </summary>
public sealed class HttpDomainEventsMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpDomainEventsMiddleware"/> class.
    /// </summary>
    /// <param name="next">The next request delegate.</param>
    /// <exception cref="ArgumentNullException"><paramref name="next"/> is null.</exception>
    public HttpDomainEventsMiddleware(RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(next);

        _next = next;
    }

    /// <summary>
    /// Invokes the rest of the pipeline and dispatches domain events from the request scope.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="dispatcher">The domain events dispatcher for the request.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task InvokeAsync(HttpContext context, IDomainEventsDispatcher dispatcher)
    {
        await _next(context);
        await dispatcher.DispatchAsync(context.RequestAborted);
    }
}
