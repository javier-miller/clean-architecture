# Domain Events And MediatR

## Core Rule

Do not add MediatR back to `Domain` or base `Infrastructure`.

The only project that should reference MediatR is:

```text
src/Kensho.CleanArchitecture.Infrastructure.MediatR
```

## Domain Event Flow

1. Domain entities raise `IDomainEvent` instances through `Entity.AddEvent`.
2. `ApplicationDbContext.AcceptChangesAsync` captures tracked `IEntity` instances.
3. `SaveChangesAsync` persists the unit of work.
4. Domain events are popped from the persisted entities.
5. `IDomainEventsManager.SubscribeEvents` queues the events.
6. The host invokes the application dispatcher. ASP.NET Core calls it through `Infrastructure.HttpEvents` middleware, and workers call it explicitly from the operation's scope.

## MediatR Adapter

`Infrastructure.MediatR` contains:

- `DomainEventNotification<TDomainEvent>`: wraps a pure `IDomainEvent` as an `INotification`.
- `MediatRDomainEventsDispatcher`: publishes wrapped events via `IPublisher`.
- `DependencyInjection`: exposes both `AddMediatRDomainEvents()` for existing MediatR registrations and `AddMediatRDomainEvents(configuration)` to configure MediatR together with dispatching.

`IDomainEventsDispatcher` lives in `Kensho.CleanArchitecture.Application.Events`. The ASP.NET Core middleware in `Infrastructure.HttpEvents` can invoke any implementation of that contract.

## Usage

See the [web and worker examples and migration steps](../../domain-events.md).

Handlers should target the wrapper:

```csharp
public sealed class MyDomainEventHandler
    : INotificationHandler<DomainEventNotification<MyDomainEvent>>
{
    public Task Handle(
        DomainEventNotification<MyDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        return Task.CompletedTask;
    }
}
```

## Important Behavior

`MediatRDomainEventsDispatcher` peeks before publishing and dequeues only after publish succeeds. If a handler throws, the failing event remains at the head of the queue while the current scope lives.

`ScopedDomainEventsManager` stores the queue in memory for the dependency injection scope. The default registrations from `AddInfrastructureCore<TDbContext>()` and either `AddMediatRDomainEvents()` overload use the same scoped service and preserve existing custom registrations.

## Checks

Use this search to ensure MediatR stays isolated:

```powershell
rg -n "MediatR|INotification|IPublisher|IMediator" src pipelines Kensho.CleanArchitecture.slnx
```

Only `Infrastructure.MediatR`, pipeline variables, and solution path references should mention MediatR.
