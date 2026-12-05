using Shuttle.Middleware;

namespace Shuttle.Mediator;

public interface IMediatorMiddleware : IMiddleware<MediatorState>
{
    Task<bool> InvokeAsync(MediatorState state, CancellationToken cancellationToken = default);
}
