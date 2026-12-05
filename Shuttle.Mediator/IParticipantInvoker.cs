using Shuttle.Middleware;

namespace Shuttle.Mediator;

/// <summary>
///     The middleware that sends the message to all participants (types and delegates) registered for its type.  It is also
///     the anchor used to insert other middleware before or after the participants are invoked.
/// </summary>
public interface IParticipantInvoker : IMiddleware<MediatorState>;
