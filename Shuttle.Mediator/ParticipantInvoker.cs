using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Mediator;

public class ParticipantInvoker(IParticipantDelegateProvider participantDelegateProvider) : IParticipantInvoker
{
    private static readonly Type ParticipantType = typeof(IParticipant<>);

    private readonly ConcurrentDictionary<(Type ParticipantType, Type MessageType), ParticipantMethodInvoker> _participantMethodInvokers = new();

    public async Task InvokeAsync(IMiddlewareContext<MediatorState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(context);
        Guard.AgainstNull(next);

        var message = context.State.Message;
        var messageType = message.GetType();
        var interfaceType = ParticipantType.MakeGenericType(messageType);
        var participants = context.ServiceProvider.GetServices(interfaceType).OfType<object>().ToList();

        Guard.AgainstNull(participantDelegateProvider.Delegates).TryGetValue(messageType, out var delegates);

        if (participants.Count == 0 && (delegates == null || delegates.Count == 0))
        {
            throw new InvalidOperationException(string.Format(Resources.MissingParticipantException, messageType));
        }

        foreach (var participant in participants)
        {
            await GetParticipantMethodInvoker(participant.GetType(), messageType, interfaceType).InvokeAsync(participant, message, cancellationToken).ConfigureAwait(false);
        }

        if (delegates != null)
        {
            foreach (var participantDelegate in delegates)
            {
                await ((Task)participantDelegate.Handler.DynamicInvoke(participantDelegate.GetParameters(context.ServiceProvider, message, cancellationToken))!).ConfigureAwait(false);
            }
        }

        await next(cancellationToken).ConfigureAwait(false);
    }

    private ParticipantMethodInvoker GetParticipantMethodInvoker(Type participantType, Type messageType, Type interfaceType)
    {
        return _participantMethodInvokers.GetOrAdd((participantType, messageType), _ =>
        {
            var methodInfo = participantType.GetInterfaceMap(interfaceType).TargetMethods.SingleOrDefault();

            return methodInfo == null
                ? throw new InvalidOperationException(string.Format(Resources.ProcessMessageMethodMissingException, participantType.FullName, messageType.FullName))
                : new(methodInfo);
        });
    }
}
