using Shuttle.Contract;

namespace Shuttle.Mediator;

/// <summary>
///     The state of a single `IMediator.SendAsync` invocation, passed to every middleware in the mediator middleware.
/// </summary>
public class MediatorState(object message)
{
    public object Message { get; } = Guard.AgainstNull(message);
}
