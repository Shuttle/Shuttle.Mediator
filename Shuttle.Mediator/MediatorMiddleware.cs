using Shuttle.Middleware;

namespace Shuttle.Mediator;

/// <summary>
///     The default composite middleware invoked by `IMediator.SendAsync(object, CancellationToken)`.  Its base definition
///     contains only `IParticipantInvoker`; additional middleware may be added using `MediatorBuilder.ConfigureMiddleware`.
/// </summary>
public class MediatorMiddleware(IServiceProvider serviceProvider) : Middleware<MediatorState>(serviceProvider), IMediatorMiddleware;
