using Kensho.CleanArchitecture.Domain;
using Kensho.CleanArchitecture.Domain.Events;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kensho.CleanArchitecture.Tests;

internal sealed class EventsDbContext(DbContextOptions<EventsDbContext> options, IDomainEventsManager eventsManager)
    : ApplicationDbContext<EventsDbContext>(options, eventsManager)
{
    public DbSet<EventRecord> Records => Set<EventRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EventRecord>().ToTable(table =>
            table.HasCheckConstraint("CK_Records_PositiveId", "Id > 0"));
    }
}

internal sealed class EventRecord : Entity<int>
{
    private EventRecord() { }

    public EventRecord(int id, string eventName) : base(id)
    {
        AddEvent(new RecordSaved(eventName));
    }
}

public sealed record RecordSaved(string Name) : IDomainEvent;
