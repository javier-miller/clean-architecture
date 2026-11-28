using Kensho.CleanArchitecture.Domain.Events;

namespace Kensho.CleanArchitecture.Infrastructure.Persistence;

/// <summary>
/// Holds pending domain events in memory for the current dependency injection scope.
/// </summary>
public class ScopedDomainEventsManager : IDomainEventsManager
{
    private readonly Queue<IDomainEvent> _events = new();

    /// <inheritdoc />
    public void SubscribeEvents(IEnumerable<IDomainEvent> events)
    {
        foreach (var domainEvent in events)
        {
            _events.Enqueue(domainEvent);
        }
    }

    /// <inheritdoc />
    public Queue<IDomainEvent> GetEvents() => _events;
}
