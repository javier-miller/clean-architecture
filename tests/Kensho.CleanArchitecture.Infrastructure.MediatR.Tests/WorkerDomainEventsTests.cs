using Kensho.CleanArchitecture.Application.Common.Persistence;
using Kensho.CleanArchitecture.Application.Events;
using Kensho.CleanArchitecture.Domain.Events;
using Kensho.CleanArchitecture.Infrastructure.MediatR;
using Kensho.CleanArchitecture.Infrastructure.MediatR.Events;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kensho.CleanArchitecture.Tests;

public class WorkerDomainEventsTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Worker_saves_and_dispatches_from_the_same_scope(bool registerMediatRFirst, bool configureMediatRInline)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var log = new DispatchLog();
        var services = CreateServices(log);

        if (registerMediatRFirst)
            AddMediatR(services, configureMediatRInline);

        services.AddInfrastructureCore<EventsDbContext>(options => options.UseSqlite(connection));

        if (!registerMediatRFirst)
            AddMediatR(services, configureMediatRInline);

        Assert.Single(services, registration => registration.ServiceType == typeof(IDomainEventsManager));
        await using var provider = BuildProvider(services);
        await using var operation = provider.CreateAsyncScope();
        var dbContext = operation.ServiceProvider.GetRequiredService<EventsDbContext>();
        var unitOfWork = operation.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await dbContext.Database.EnsureCreatedAsync();

        dbContext.Records.Add(new EventRecord(1, "first"));
        await unitOfWork.AcceptChangesAsync();
        dbContext.Records.Add(new EventRecord(2, "second"));
        await unitOfWork.AcceptChangesAsync();

        Assert.Equal(2, await dbContext.Records.CountAsync());
        Assert.Empty(log.Attempts);

        await using var otherOperation = provider.CreateAsyncScope();
        await otherOperation.ServiceProvider.GetRequiredService<IDomainEventsDispatcher>().DispatchAsync();
        Assert.Empty(log.Attempts);
        Assert.NotSame(
            operation.ServiceProvider.GetRequiredService<IDomainEventsManager>().GetEvents(),
            otherOperation.ServiceProvider.GetRequiredService<IDomainEventsManager>().GetEvents());

        using var cancellation = new CancellationTokenSource();
        var dispatcher = operation.ServiceProvider.GetRequiredService<IDomainEventsDispatcher>();
        await dispatcher.DispatchAsync(cancellation.Token);
        await dispatcher.DispatchAsync(cancellation.Token);

        Assert.Equal(new[] { "first", "second" }, log.Attempts);
        Assert.Collection(log.Published,
            first => Assert.Equal(("first", cancellation.Token), first),
            second => Assert.Equal(("second", cancellation.Token), second));
    }

    [Fact]
    public async Task Failed_save_does_not_add_events_to_the_queue()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var log = new DispatchLog();
        var services = CreateServices(log);
        services.AddInfrastructureCore<EventsDbContext>(options => options.UseSqlite(connection));
        AddMediatR(services, configureMediatRInline: true);

        await using var provider = BuildProvider(services);
        await using var operation = provider.CreateAsyncScope();
        var dbContext = operation.ServiceProvider.GetRequiredService<EventsDbContext>();
        var unitOfWork = operation.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await dbContext.Database.EnsureCreatedAsync();

        dbContext.Records.Add(new EventRecord(1, "saved"));
        await unitOfWork.AcceptChangesAsync();

        var rejected = new EventRecord(-1, "unsaved");
        dbContext.Records.Add(rejected);
        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.AcceptChangesAsync());

        Assert.Equal(new RecordSaved("unsaved"), Assert.Single(rejected.PopDomainEvents()));
        Assert.Equal(1, await dbContext.Records.CountAsync());

        await operation.ServiceProvider.GetRequiredService<IDomainEventsDispatcher>().DispatchAsync();
        Assert.Equal("saved", Assert.Single(log.Attempts));
    }

    [Fact]
    public async Task Failed_publication_keeps_the_event_at_the_head_until_it_succeeds()
    {
        var log = new DispatchLog { FailOn = "second" };
        var services = CreateServices(log);
        AddMediatR(services, configureMediatRInline: false);

        await using var provider = BuildProvider(services);
        await using var operation = provider.CreateAsyncScope();
        var eventsManager = operation.ServiceProvider.GetRequiredService<IDomainEventsManager>();
        eventsManager.SubscribeEvents([new RecordSaved("first"), new RecordSaved("second"), new RecordSaved("third")]);
        var dispatcher = operation.ServiceProvider.GetRequiredService<IDomainEventsDispatcher>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => dispatcher.DispatchAsync());

        Assert.Equal(new[] { "first", "second" }, log.Attempts);
        Assert.Equal("first", Assert.Single(log.Published).Name);
        Assert.Collection(eventsManager.GetEvents(),
            head => Assert.Equal(new RecordSaved("second"), head),
            tail => Assert.Equal(new RecordSaved("third"), tail));

        log.FailOn = null;
        await dispatcher.DispatchAsync();

        Assert.Equal(new[] { "first", "second", "second", "third" }, log.Attempts);
        Assert.Equal(new[] { "first", "second", "third" }, log.Published.Select(item => item.Name));
        Assert.Empty(eventsManager.GetEvents());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registration_preserves_consumer_services(bool configureMediatRInline)
    {
        var services = CreateServices(new DispatchLog());
        services.AddScoped<IDomainEventsManager, CustomEventsManager>();
        services.AddScoped<IDomainEventsDispatcher, CustomDispatcher>();
        services.AddInfrastructureCore<EventsDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        AddMediatR(services, configureMediatRInline);

        await using var provider = BuildProvider(services);
        await using var operation = provider.CreateAsyncScope();

        Assert.IsType<CustomEventsManager>(Assert.Single(operation.ServiceProvider.GetServices<IDomainEventsManager>()));
        Assert.IsType<CustomDispatcher>(Assert.Single(operation.ServiceProvider.GetServices<IDomainEventsDispatcher>()));
    }

    [Fact]
    public void Non_web_consumer_uses_only_the_core_shared_framework()
    {
        var runtimeConfig = Path.ChangeExtension(typeof(WorkerDomainEventsTests).Assembly.Location, "runtimeconfig.json");

        Assert.DoesNotContain("Microsoft.AspNetCore.App", File.ReadAllText(runtimeConfig));
    }

    private static ServiceCollection CreateServices(DispatchLog log)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(log);
        return services;
    }

    private static ServiceProvider BuildProvider(IServiceCollection services) =>
        services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

    private static void AddMediatR(IServiceCollection services, bool configureMediatRInline)
    {
        static void Configure(MediatRServiceConfiguration configuration) =>
            configuration.RegisterServicesFromAssemblyContaining<RecordSavedHandler>();

        if (configureMediatRInline)
        {
            services.AddMediatRDomainEvents(Configure);
        }
        else
        {
            services.AddMediatR(Configure);
            services.AddMediatRDomainEvents();
        }
    }

    private sealed class CustomEventsManager : IDomainEventsManager
    {
        public void SubscribeEvents(IEnumerable<IDomainEvent> events) => throw new NotSupportedException();

        public Queue<IDomainEvent> GetEvents() => throw new NotSupportedException();
    }

    private sealed class CustomDispatcher : IDomainEventsDispatcher
    {
        public Task DispatchAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

public sealed class DispatchLog
{
    public string? FailOn { get; set; }
    public List<string> Attempts { get; } = [];
    public List<(string Name, CancellationToken Token)> Published { get; } = [];
}

public sealed class RecordSavedHandler(DispatchLog log) : INotificationHandler<DomainEventNotification<RecordSaved>>
{
    public Task Handle(DomainEventNotification<RecordSaved> notification, CancellationToken cancellationToken)
    {
        var name = notification.DomainEvent.Name;
        log.Attempts.Add(name);

        if (name == log.FailOn)
            throw new InvalidOperationException($"Failed to publish {name}.");

        log.Published.Add((name, cancellationToken));
        return Task.CompletedTask;
    }
}
