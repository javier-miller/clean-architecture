# Current State

## Solution Shape

The solution contains five packable class library projects:

- `src/Kensho.CleanArchitecture.Domain/Kensho.CleanArchitecture.Domain.csproj`
- `src/Kensho.CleanArchitecture.Application/Kensho.CleanArchitecture.Application.csproj`
- `src/Kensho.CleanArchitecture.Infrastructure/Kensho.CleanArchitecture.Infrastructure.csproj`
- `src/Kensho.CleanArchitecture.Infrastructure.MediatR/Kensho.CleanArchitecture.Infrastructure.MediatR.csproj`
- `src/Kensho.CleanArchitecture.Infrastructure.HttpEvents/Kensho.CleanArchitecture.Infrastructure.HttpEvents.csproj`

Dependency direction:

```text
Domain
  <- Application
      <- Infrastructure
          <- Infrastructure.MediatR
      <- Infrastructure.HttpEvents
```

`Kensho.CleanArchitecture.slnx` includes the five library projects and the test projects.

## Intent

The packages provide a reusable Clean Architecture foundation for .NET 10 hosts:

- `Domain`: base entity, aggregate, value object, and domain event abstractions.
- `Application`: persistence and domain event dispatch contracts.
- `Infrastructure`: EF Core implementation pieces, DbContext base, repository, specification implementation, and a scoped in-memory domain event queue.
- `Infrastructure.MediatR`: optional MediatR adapter that dispatches queued domain events as MediatR notifications.
- `Infrastructure.HttpEvents`: optional ASP.NET Core middleware that invokes the application's dispatcher at the end of the downstream request pipeline.

## Recent Architectural Changes

MediatR was removed from `Domain` and base `Infrastructure`.

`IDomainEvent` is now a clean domain marker:

```csharp
public interface IDomainEvent;
```

The old unused `src/Kensho.CleanArchitecture.Domain/SparkyCodeStudios.Core.Domain.csproj` was deleted because it was not in the solution or pipeline and could confuse maintenance.

`ApplicationDbContext.AcceptChangesAsync` now saves changes first, then pops and queues domain events. This avoids queuing events for changes that fail to persist.

The default domain event queue is shared by the DbContext and dispatcher within one scope. ASP.NET Core hosts can use middleware to dispatch, and workers dispatch explicitly from the operation's scope. See the [domain events setup and migration guide](../../domain-events.md).

## Infrastructure Registration

`AddInfrastructureCore<TDbContext>` registers:

- default `TDbContext` through EF Core `AddDbContext`;
- keyed readonly `TDbContext` with key `"readonly"` and `QueryTrackingBehavior.NoTracking`;
- `IUnitOfWork`;
- `ISpecificationFactory`;
- `IRepositoryFactory`;
- scoped `IDomainEventsManager` using `ScopedDomainEventsManager`.

Concrete repositories are registered through `AddRepository<TService, TImplementation, TEntity, TDbContext>`, which registers both the normal scoped repository and the keyed `"readonly"` repository used by `RepositoryFactory.GetReadRepository<TRepository>()`.

## Build Notes

Validate changes with:

```powershell
dotnet build .\Kensho.CleanArchitecture.slnx -c Release -p:GeneratePackageOnBuild=false
dotnet test .\Kensho.CleanArchitecture.slnx -c Release --no-build
```
