using Shuttle.Contract;

namespace Shuttle.Mediator;

public static class MediatorExtensions
{
    extension(IMediator mediator)
    {
        /// <summary>
        ///     Sends the message using the default `MediatorMiddleware`.
        /// </summary>
        /// <returns>`true` when all middleware has been invoked; `false` when a middleware aborted the invocation.</returns>
        public Task<bool> SendAsync(object message, CancellationToken cancellationToken = default)
        {
            return Guard.AgainstNull(mediator).SendAsync<MediatorMiddleware>(message, cancellationToken);
        }
    }
}
