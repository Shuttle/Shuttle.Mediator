using Shuttle.Middleware;

namespace Shuttle.Mediator;

public interface IMediator
{
    /// <summary>
    ///     Sends the message using the given composite middleware, which has to be registered using
    ///     `MediatorBuilder.AddMiddleware{TMiddleware}`.  Participants are only invoked when its definition contains
    ///     `IParticipantInvoker`.
    /// </summary>
    /// <returns>`true` when all middleware has been invoked; `false` when a middleware aborted the invocation.</returns>
    Task<bool> SendAsync<TMiddleware>(object message, CancellationToken cancellationToken = default) where TMiddleware : Middleware<MediatorState>;
}
