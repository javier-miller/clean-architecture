using System.Collections.Concurrent;
using Kensho.CleanArchitecture.Application.Common.Persistence;
using Kensho.CleanArchitecture.Application.Events;
using Kensho.CleanArchitecture.Domain.Events;
using Kensho.CleanArchitecture.Infrastructure.HttpEvents;
using Kensho.CleanArchitecture.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Kensho.CleanArchitecture.Tests;

public class HttpDomainEventsTests
{
    [Fact]
    public async Task Each_request_dispatches_its_own_events_after_the_downstream_pipeline()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var requestAborted = new CancellationTokenSource();
        var journal = new DispatchJournal();
        var firstRequestSaved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resumeFirstRequest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var builder = CreateBuilder(journal);
        builder.Services.AddInfrastructureCore<EventsDbContext>(options => options.UseSqlite(connection));
        await using var app = builder.Build();

        await using (var setup = app.Services.CreateAsyncScope())
        {
            var dbContext = setup.ServiceProvider.GetRequiredService<EventsDbContext>();
            await dbContext.Database.EnsureCreatedAsync();
        }

        app.UseHttpDomainEvents();
        app.Use(async (context, next) =>
        {
            await next(context);
            journal.Steps.Enqueue($"{context.Request.Path} pipeline finished");
        });
        app.Run(async context =>
        {
            if (context.Request.Path == "/first")
            {
                context.RequestAborted = requestAborted.Token;
                await SaveAsync(context, 1, "first");
                await SaveAsync(context, 2, "second");
                firstRequestSaved.SetResult();
                await resumeFirstRequest.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
            else
            {
                await SaveAsync(context, 3, "third");
            }
        });

        await app.StartAsync();
        using var client = app.GetTestClient();
        var firstRequest = client.PostAsync("/first", content: null);
        try
        {
            await firstRequestSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Empty(journal.Steps);

            using var secondResponse = await client.PostAsync("/second", content: null);
            secondResponse.EnsureSuccessStatusCode();
            Assert.Equal(new[] { "/second pipeline finished", "third" }, journal.Steps);
        }
        finally
        {
            resumeFirstRequest.TrySetResult();
        }

        using var firstResponse = await firstRequest;
        firstResponse.EnsureSuccessStatusCode();
        Assert.Equal(new[] { "/second pipeline finished", "third", "/first pipeline finished", "first", "second" },
            journal.Steps);
        Assert.Collection(journal.Calls,
            second => Assert.Equal(new[] { "third" }, second.EventNames),
            first =>
            {
                Assert.Equal(new[] { "first", "second" }, first.EventNames);
                Assert.Equal(requestAborted.Token, first.Token);
            });
    }

    [Fact]
    public async Task Pipeline_exception_propagates_without_dispatching()
    {
        var journal = new DispatchJournal();
        var builder = CreateBuilder(journal);
        builder.Services.AddInfrastructureCore<EventsDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        var failure = new InvalidOperationException("The endpoint failed.");
        await using var app = builder.Build();
        app.UseHttpDomainEvents();
        app.Run(context =>
        {
            var events = context.RequestServices.GetRequiredService<IDomainEventsManager>();
            events.SubscribeEvents([new RecordSaved("pending")]);
            return Task.FromException(failure);
        });

        await app.StartAsync();
        using var client = app.GetTestClient();
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetAsync("/"));

        Assert.Same(failure, thrown);
        Assert.Empty(journal.Calls);
    }

    private static async Task SaveAsync(HttpContext context, int id, string eventName)
    {
        var dbContext = context.RequestServices.GetRequiredService<EventsDbContext>();
        dbContext.Records.Add(new EventRecord(id, eventName));
        await context.RequestServices.GetRequiredService<IUnitOfWork>().AcceptChangesAsync(context.RequestAborted);
    }

    private static WebApplicationBuilder CreateBuilder(DispatchJournal journal)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Host.UseDefaultServiceProvider(options => options.ValidateScopes = true);
        builder.Services.AddSingleton(journal);
        builder.Services.AddScoped<IDomainEventsDispatcher, RecordingDispatcher>();
        return builder;
    }

    private sealed class DispatchJournal
    {
        public ConcurrentQueue<string> Steps { get; } = new();
        public ConcurrentQueue<DispatchCall> Calls { get; } = new();
    }

    private sealed record DispatchCall(IReadOnlyList<string> EventNames, CancellationToken Token);

    private sealed class RecordingDispatcher(IDomainEventsManager eventsManager, DispatchJournal journal)
        : IDomainEventsDispatcher
    {
        public Task DispatchAsync(CancellationToken cancellationToken = default)
        {
            var names = new List<string>();
            var events = eventsManager.GetEvents();
            while (events.TryDequeue(out var domainEvent))
            {
                var name = ((RecordSaved)domainEvent).Name;
                journal.Steps.Enqueue(name);
                names.Add(name);
            }

            journal.Calls.Enqueue(new DispatchCall(names, cancellationToken));
            return Task.CompletedTask;
        }
    }
}
