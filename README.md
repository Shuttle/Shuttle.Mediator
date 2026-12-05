# Shuttle.Mediator

The Shuttle.Mediator package provides a [mediator pattern](https://en.wikipedia.org/wiki/Mediator_pattern) implementation built on [Shuttle.Middleware](https://github.com/Shuttle/Shuttle.Middleware).

## Packages

All of the following packages are developed in the [Shuttle.Mediator](https://github.com/Shuttle/Shuttle.Mediator) repository and released together using the same (lock-step) version:

| Package | Description |
| --- | --- |
| `Shuttle.Mediator` | The core mediator. |
| `Shuttle.Mediator.OpenTelemetry` | OpenTelemetry instrumentation (see its [README](Shuttle.Mediator.OpenTelemetry/README.md)). |

## Installation

```bash
dotnet add package Shuttle.Mediator
```

## Configuration

Register the `IMediator` dependency along with all the relevant `IParticipant` dependencies.

You can register the mediator using `IServiceCollection`:

```csharp
services.AddMediator(options =>
{
    options.Sending += async (args, cancellationToken) => await Task.CompletedTask;
}).AddParticipantsFrom(assembly);
```

`AddMediator` also registers the default `MediatorMiddleware` and the `IParticipantInvoker` middleware (see [Middleware](#middleware)).

The `AddMediator` method returns a `MediatorBuilder` that can be used to further configure the mediator:

```csharp
services.AddMediator()
    .AddParticipantsFrom(assembly)
    .AddParticipantsFrom(new[] { assembly1, assembly2 })
    .AddParticipant<Participant>()
    .AddParticipant(participantType)
    
    // The default service lifetime, Scoped, can be explicitly overidden:
    .AddParticipant(participantType, _ => ServiceLifetime.Transient)
    
    // Instance registration
    .AddParticipant(participant)
    
    // Delegate registration
    .AddParticipant(async (UserCreated message, CancellationToken cancellationToken) =>
    {
        await Task.CompletedTask;
    })

    // Delegate registration with dependency injection
    .AddParticipant(async (UserCreated message, IService service, CancellationToken cancellationToken) =>
    {
        await service.DoSomethingAsync(message);
    })

    // Middleware
    .AddMiddleware<IValidationMiddleware, ValidationMiddleware>()
    .ConfigureMiddleware(definition => definition.InsertBefore<IParticipantInvoker, IValidationMiddleware>())
    .AddMiddleware<TransactionalMediatorMiddleware>(definition => definition
        .Add<ITransactionScopeMiddleware>()
        .Add<IParticipantInvoker>())
    .ConfigureMiddleware<TransactionalMediatorMiddleware>(definition => definition.InsertBefore<IParticipantInvoker, IValidationMiddleware>());
```

| Method | Description |
| --- | --- |
| `AddMiddleware<TService, TImplementation>()` | Registers a single middleware (scoped) that may be used in a mediator middleware definition. |
| `ConfigureMiddleware(configure)` | Modifies the definition of the default `MediatorMiddleware`. |
| `AddMiddleware<TMiddleware>(define)` | Registers a specific mediator middleware (`Middleware<MediatorState>`) along with its definition. |
| `ConfigureMiddleware<TMiddleware>(configure)` | Modifies the definition of a specific mediator middleware. |

## Usage

```csharp
// Define a message
public class UserCreated
{
    public string UserName { get; set; }
}

// Create participants
public class EmailNotificationParticipant : IParticipant<UserCreated>
{
    public Task HandleAsync(UserCreated message, CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"Sending welcome email to {message.UserName}");
        return Task.CompletedTask;
    }
}

public class AuditLogParticipant : IParticipant<UserCreated>
{
    public Task HandleAsync(UserCreated message, CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"Auditing user creation: {message.UserName}");
        return Task.CompletedTask;
    }
}

// Send the message using the default middleware
await mediator.SendAsync(new UserCreated { UserName = "john.doe" });

// Send the message using a specific middleware
await mediator.SendAsync<TransactionalMediatorMiddleware>(new UserCreated { UserName = "john.doe" });
```

## `IMediator`

The core interface is the `IMediator` interface and the default implementation provided is the `Mediator` class.

```csharp
public interface IMediator
{
    Task<bool> SendAsync<TMiddleware>(object message, CancellationToken cancellationToken = default) where TMiddleware : Middleware<MediatorState>;
}
```

`SendAsync<TMiddleware>` creates a new `MediatorState` for the message and invokes the given composite middleware against it.  The middleware has to be registered (`AddMediator` registers the default `MediatorMiddleware`; use `MediatorBuilder.AddMiddleware<TMiddleware>` for any other).

Sending a message using the default middleware is provided as an extension method on `IMediator` (`MediatorExtensions`), so an `IMediator` implementation, mock, or decorator only has to deal with `SendAsync<TMiddleware>`:

```csharp
// Calls `mediator.SendAsync<MediatorMiddleware>(message, cancellationToken)`
Task<bool> SendAsync(object message, CancellationToken cancellationToken = default);
```

Both return `true` when all middleware has been invoked, or `false` when a middleware aborted the invocation.

Participant types are instantiated from the `IServiceProvider` instance. This means that it depends on how you register the type as to the behavior.

## Middleware

Every `SendAsync` call creates a new `MediatorState`, which exposes the `Message`, and invokes a composite middleware (`Middleware<MediatorState>`) against it.

### `IParticipantInvoker`

The `IParticipantInvoker` middleware sends the message to all the participants that implement `IParticipant<T>`, where `T` is the type of the message, along with all the delegates registered for the message type, and then calls `next`.  An `InvalidOperationException` is thrown when there is no participant or delegate for the message type.

`IParticipantInvoker` is also the anchor for inserting other middleware before or after the participants are invoked.

### Default middleware

The default `MediatorMiddleware` contains only the `IParticipantInvoker` middleware.  Additional middleware may be inserted into its definition:

```csharp
public interface IValidationMiddleware : IMiddleware<MediatorState>;

public class ValidationMiddleware : IValidationMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<MediatorState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        if (!IsValid(context.State.Message))
        {
            context.Abort(); // participants are not invoked; `SendAsync` returns `false`
            return;
        }

        await next(cancellationToken);
    }
}

services.AddMediator()
    .AddParticipantsFrom(assembly)
    .AddMiddleware<IValidationMiddleware, ValidationMiddleware>()
    .ConfigureMiddleware(definition => definition.InsertBefore<IParticipantInvoker, IValidationMiddleware>());
```

A middleware written against `object` (`IMiddleware<object>`), such as a `TransactionScope` middleware, can be used in any mediator middleware.

### Specific middleware

A separate composite middleware may be registered and invoked explicitly using `SendAsync<TMiddleware>`.  Its definition has to contain `IParticipantInvoker` for the participants to be invoked:

```csharp
public class TransactionalMediatorMiddleware(IServiceProvider serviceProvider) : Middleware<MediatorState>(serviceProvider);

services.AddMediator()
    .AddMiddleware<TransactionalMediatorMiddleware>(definition => definition
        .Add<ITransactionScopeMiddleware>()
        .Add<IParticipantInvoker>());

await mediator.SendAsync<TransactionalMediatorMiddleware>(new UserCreated { UserName = "john.doe" });
```

All middleware definitions are validated by `Shuttle.Middleware`: on host startup, or when first used.  See the [Shuttle.Middleware](https://github.com/Shuttle/Shuttle.Middleware) documentation for nesting, aborting, ambient context (e.g. `TransactionScope`), and the per-middleware events on `MiddlewareOptions`.

## `IParticipant` implementations

```csharp
public interface IParticipant<in T>
{
    Task HandleAsync(T message, CancellationToken cancellationToken = default);
}
```

A participant would handle the message that is sent using the mediator.  There may be any number of participants that process the message, but there must be **at least one** participant or delegate registered for the message type.

## Design philosophy

There are no *request/response* semantics and the design philosophy here is that the message encapsulates the state that is passed along in a *pipes & filters* approach.  Cross-cutting concerns (validation, transactions, logging) are implemented as middleware rather than participants.

## `MediatorOptions`

The `MediatorOptions` class provides the following events:

- `Sending`: An `AsyncEvent<SendEventArgs>` that is raised before the middleware is invoked.
- `Sent`: An `AsyncEvent<SendEventArgs>` that is raised after the middleware has been invoked; `SendEventArgs.Completed` is `false` when a middleware aborted the invocation.  `Sent` is not raised when the middleware throws an exception.

The lifecycle events of each individual middleware are available on `MiddlewareOptions` (see `services.AddMiddleware(options => ...)`).

## Considerations

If you have a rather predictable sequential workflow and you require something with faster execution then you may wish to consider the [Shuttle.Pipelines](https://www.pendel.co.za/shuttle/shuttle-pipelines.html) package.  

Performing a benchmark for your use-case would be able to indicate the more suitable option.
