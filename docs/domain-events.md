# Domain events

`IUnitOfWork.AcceptChangesAsync()` saves changes and then collects domain events from the tracked entities. The default `IDomainEventsManager` holds those events in an in-memory queue shared by the DbContext and dispatcher within the same dependency injection scope. Each HTTP request or worker operation has its own scope.

MediatR publishes events in queue order as `DomainEventNotification<TDomainEvent>`. A failed save adds no events to the queue. When publication fails, the failed event stays at the head of the queue, and events that already published successfully have been removed. A second dispatch on an empty queue publishes nothing. Keep saving and dispatching sequential within each scope. Pending events live only until that scope is disposed.

Both examples use an application-defined `OrdersDbContext` derived from `ApplicationDbContext<OrdersDbContext>`, an `Order.Confirm()` method that raises an event, and an `OrderConfirmedHandler` that handles its MediatR notification. They use the `Microsoft.EntityFrameworkCore.SqlServer` provider and an `Orders` connection string.

## ASP.NET Core API

Reference `Kensho.CleanArchitecture.Infrastructure` for persistence, `Kensho.CleanArchitecture.Infrastructure.MediatR` for publication, and `Kensho.CleanArchitecture.Infrastructure.HttpEvents` for dispatch at the end of the request pipeline.

```csharp
using Kensho.CleanArchitecture.Infrastructure.HttpEvents;
using Kensho.CleanArchitecture.Infrastructure.MediatR;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInfrastructureCore<OrdersDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Orders")));
builder.Services.AddMediatRDomainEvents(configuration =>
    configuration.RegisterServicesFromAssemblyContaining<OrderConfirmedHandler>());

var app = builder.Build();
app.UseHttpDomainEvents();

app.MapPost("/orders/{orderId:guid}/confirm", async (
    Guid orderId, OrdersDbContext db, CancellationToken cancellationToken) =>
{
    var order = await db.Orders.SingleAsync(order => order.Id == orderId, cancellationToken);
    order.Confirm();
    await db.AcceptChangesAsync(cancellationToken);
    return Results.NoContent();
});

app.Run();
```

`UseHttpDomainEvents()` uses the request-scoped `IDomainEventsDispatcher` and passes `HttpContext.RequestAborted` to `DispatchAsync()`. Dispatch runs after the downstream pipeline returns normally, regardless of the HTTP status code. An exception that leaves the downstream pipeline propagates without dispatch. Register exception-handling middleware before `UseHttpDomainEvents()` if it should handle failures from the endpoint or the dispatcher.

To use a different publisher, register your own scoped implementation of `Kensho.CleanArchitecture.Application.Events.IDomainEventsDispatcher` and keep `UseHttpDomainEvents()` in the pipeline.

## Worker

Reference `Kensho.CleanArchitecture.Infrastructure` and `Kensho.CleanArchitecture.Infrastructure.MediatR` in a .NET 10 Worker Service. This worker takes an order ID from the command line, processes one operation, and stops. A worker that processes multiple messages creates a new scope for each operation.

```csharp
using Kensho.CleanArchitecture.Application.Events;
using Kensho.CleanArchitecture.Infrastructure.MediatR;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder();
builder.Services.AddInfrastructureCore<OrdersDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Orders")));
builder.Services.AddMediatRDomainEvents(configuration =>
    configuration.RegisterServicesFromAssemblyContaining<OrderConfirmedHandler>());
builder.Services.AddSingleton(new ConfirmOrder(Guid.Parse(args[0])));
builder.Services.AddHostedService<ConfirmOrderWorker>();
await builder.Build().RunAsync();

public sealed record ConfirmOrder(Guid OrderId);

public sealed class ConfirmOrderWorker(
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime,
    ConfirmOrder work) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventsDispatcher>();

        var order = await db.Orders.SingleAsync(order => order.Id == work.OrderId, stoppingToken);
        order.Confirm();
        await db.AcceptChangesAsync(stoppingToken);
        await dispatcher.DispatchAsync(stoppingToken);

        lifetime.StopApplication();
    }
}
```

The same scoped operation works in a console application. When building a bare `ServiceCollection`, call `services.AddLogging()` to supply the logging services MediatR uses. The .NET Generic Host supplies them by default.

If the host already registers MediatR, call `AddMediatRDomainEvents()` without the configuration callback. Both overloads use the same scoped queue registration as `AddInfrastructureCore<TDbContext>()` and respect existing `IDomainEventsManager` and `IDomainEventsDispatcher` registrations.

## Migrating from `UseMediatRDomainEvents()`

1. Update the Kensho packages to matching versions. Add `Kensho.CleanArchitecture.Infrastructure.HttpEvents` in ASP.NET Core hosts. `Infrastructure.HttpEvents` references `Application` for the dispatcher contract. `Infrastructure` and `Infrastructure.MediatR` can be used in hosts without an ASP.NET Core framework reference.
2. Import `Kensho.CleanArchitecture.Infrastructure.HttpEvents` and replace `app.UseMediatRDomainEvents()` with `app.UseHttpDomainEvents()`. Keep `AddMediatRDomainEvents(...)` inside service registration if the app publishes through MediatR. For code that referenced `MediatRDomainEventsMiddleware` directly, its replacement is `Kensho.CleanArchitecture.Infrastructure.HttpEvents.Events.HttpDomainEventsMiddleware`.
3. Change imports for `IDomainEventsDispatcher` from `Kensho.CleanArchitecture.Infrastructure.MediatR.Events` to `Kensho.CleanArchitecture.Application.Events`. The method is `Task DispatchAsync(CancellationToken cancellationToken = default)`. MediatR notification handlers still import `Kensho.CleanArchitecture.Infrastructure.MediatR.Events` for `DomainEventNotification<TDomainEvent>`.
4. Remove explicit registrations of `HttpContextDomainEventsManager` to use the built-in scoped queue. If you reference the implementation directly, use `Kensho.CleanArchitecture.Infrastructure.Persistence.ScopedDomainEventsManager`. Hosts using `IHttpContextAccessor` elsewhere can register it with `AddHttpContextAccessor()`.
