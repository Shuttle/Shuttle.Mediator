using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Middleware;

namespace Shuttle.Mediator.Tests;

public interface ITraceMiddleware : IMiddleware<MediatorState>;

public class TraceMiddleware(List<string> trace) : ITraceMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<MediatorState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        trace.Add("trace-before");

        await next(cancellationToken);

        trace.Add("trace-after");
    }
}

public interface IAbortMiddleware : IMiddleware<MediatorState>;

public class AbortMiddleware : IAbortMiddleware
{
    public Task InvokeAsync(IMiddlewareContext<MediatorState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        context.Abort();

        return Task.CompletedTask;
    }
}

public class TracedMediatorMiddleware(IServiceProvider serviceProvider) : Middleware<MediatorState>(serviceProvider);

public class NoParticipantMediatorMiddleware(IServiceProvider serviceProvider) : Middleware<MediatorState>(serviceProvider);

[TestFixture]
public class MiddlewareFixture
{
    private static ServiceProvider BuildServiceProvider(List<string> trace, Action<MediatorBuilder> configure)
    {
        var services = new ServiceCollection();

        services.AddSingleton(trace);

        var builder = services.AddMediator()
            .AddParticipant(async (WriteMessage _) =>
            {
                trace.Add("participant");

                await Task.CompletedTask;
            })
            .AddMiddleware<ITraceMiddleware, TraceMiddleware>()
            .AddMiddleware<IAbortMiddleware, AbortMiddleware>();

        configure(builder);

        var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IStartupValidator>().Validate();

        return serviceProvider;
    }

    [Test]
    public async Task Should_be_able_to_insert_middleware_into_the_default_middleware_async()
    {
        var trace = new List<string>();

        await using var serviceProvider = BuildServiceProvider(trace, builder => builder.ConfigureMiddleware(definition => definition.InsertBefore<IParticipantInvoker, ITraceMiddleware>()));
        await using var scope = serviceProvider.CreateAsyncScope();

        Assert.That(await scope.ServiceProvider.GetRequiredService<IMediator>().SendAsync(new WriteMessage()), Is.True);
        Assert.That(trace, Is.EqualTo(new[] { "trace-before", "participant", "trace-after" }));
    }

    [Test]
    public async Task Should_be_able_to_send_using_a_specific_middleware_async()
    {
        var trace = new List<string>();

        await using var serviceProvider = BuildServiceProvider(trace, builder => builder.AddMiddleware<TracedMediatorMiddleware>(definition => definition
            .Add<ITraceMiddleware>()
            .Add<IParticipantInvoker>()));
        await using var scope = serviceProvider.CreateAsyncScope();

        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        await mediator.SendAsync(new WriteMessage());

        Assert.That(trace, Is.EqualTo(new[] { "participant" }));

        trace.Clear();

        await mediator.SendAsync<TracedMediatorMiddleware>(new WriteMessage());

        Assert.That(trace, Is.EqualTo(new[] { "trace-before", "participant", "trace-after" }));
    }

    [Test]
    public async Task Should_not_invoke_participants_when_aborted_async()
    {
        var trace = new List<string>();
        bool? completed = null;

        await using var serviceProvider = BuildServiceProvider(trace, builder =>
        {
            builder.ConfigureMiddleware(definition => definition.InsertBefore<IParticipantInvoker, IAbortMiddleware>());
            builder.Services.Configure<MediatorOptions>(options => options.Sent += (args, _) =>
            {
                completed = args.Completed;

                return Task.CompletedTask;
            });
        });
        await using var scope = serviceProvider.CreateAsyncScope();

        Assert.That(await scope.ServiceProvider.GetRequiredService<IMediator>().SendAsync(new WriteMessage()), Is.False);
        Assert.That(trace, Is.Empty);
        Assert.That(completed, Is.False);
    }

    [Test]
    public async Task Should_not_invoke_participants_when_the_middleware_has_no_participant_invoker_async()
    {
        var trace = new List<string>();

        await using var serviceProvider = BuildServiceProvider(trace, builder => builder.AddMiddleware<NoParticipantMediatorMiddleware>(definition => definition.Add<ITraceMiddleware>()));
        await using var scope = serviceProvider.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IMediator>().SendAsync<NoParticipantMediatorMiddleware>(new WriteMessage());

        Assert.That(trace, Is.EqualTo(new[] { "trace-before", "trace-after" }));
    }

    [Test]
    public async Task Should_throw_when_the_middleware_has_not_been_registered_async()
    {
        await using var serviceProvider = BuildServiceProvider([], _ => { });
        await using var scope = serviceProvider.CreateAsyncScope();

        Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IMediator>().SendAsync<TracedMediatorMiddleware>(new WriteMessage()));
    }

    [Test]
    public async Task Should_throw_when_there_are_no_participants_async()
    {
        await using var serviceProvider = new ServiceCollection().AddMediator().Services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();

        Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IMediator>().SendAsync(new RegisterMessage()));
    }
}
