using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;
using System.Collections.ObjectModel;
using System.Reflection;

namespace Shuttle.Mediator;

public class MediatorBuilder(IServiceCollection services)
{
    private static readonly Type ParticipantType = typeof(IParticipant<>);

    private readonly Dictionary<Type, List<ParticipantDelegate>> _delegates = new();

    public IServiceCollection Services { get; } = Guard.AgainstNull(services);

    public MediatorBuilder AddParticipant<TParticipant>()
    {
        AddParticipant(typeof(TParticipant));

        return this;
    }

    public MediatorBuilder AddParticipant(Type participantType, Func<Type, ServiceLifetime>? getServiceLifetime = null)
    {
        getServiceLifetime ??= _ => ServiceLifetime.Scoped;
        var isParticipantType = false;

        if (participantType.IsCastableTo(ParticipantType))
        {
            var participantInterface = participantType.GetInterface(ParticipantType.Name);

            if (participantInterface == null)
            {
                throw new InvalidOperationException(string.Format(Resources.InvalidParticipantTypeException, participantType.Name));
            }

            var genericType = ParticipantType.MakeGenericType(participantInterface.GetGenericArguments().First());

            Services.Add(new(genericType, participantType, getServiceLifetime(genericType)));

            isParticipantType = true;
        }

        if (!isParticipantType)
        {
            throw new InvalidOperationException(string.Format(Resources.InvalidParticipantTypeException, participantType.Name));
        }

        return this;
    }

    public MediatorBuilder AddParticipant(Delegate handler)
    {
        if (!typeof(Task).IsAssignableFrom(Guard.AgainstNull(handler).Method.ReturnType))
        {
            throw new ApplicationException(Resources.AsyncDelegateRequiredException);
        }

        var parameters = handler.Method.GetParameters();

        if (parameters.Length < 1)
        {
            throw new ApplicationException(Resources.ParticipantTypeException);
        }

        var messageType = parameters[0].ParameterType;

        _delegates.TryAdd(messageType, new());
        _delegates[messageType].Add(new(handler, handler.Method.GetParameters().Select(item => item.ParameterType)));

        return this;
    }

    public MediatorBuilder AddParticipant(object participant)
    {
        Guard.AgainstNull(participant);

        var participantType = participant.GetType();

        if (!participantType.IsCastableTo(ParticipantType))
        {
            throw new InvalidOperationException(string.Format(Resources.InvalidParticipantTypeException, participantType.Name));
        }

        var participantInterface = participantType.GetInterface(ParticipantType.Name);

        if (participantInterface == null)
        {
            throw new InvalidOperationException(string.Format(Resources.InvalidParticipantTypeException, participantType.Name));
        }

        Services.AddSingleton(ParticipantType.MakeGenericType(participantInterface.GetGenericArguments().First()), participant);

        return this;
    }

    public MediatorBuilder AddParticipantsFrom(Assembly assembly)
    {
        return AddParticipantsFrom([Guard.AgainstNull(assembly)]);
    }

    public MediatorBuilder AddParticipantsFrom(Assembly[] assemblies)
    {
        foreach (var type in assemblies.SelectMany(assembly => assembly.FindTypesCastableTo(ParticipantType)))
        {
            foreach (var @interface in type.GetInterfaces().Where(@interface => @interface.Name == ParticipantType.Name))
            {
                Services.TryAddScoped(ParticipantType.MakeGenericType(@interface.GetGenericArguments().First()), type);
            }
        }

        return this;
    }

    /// <summary>
    ///     Modifies the definition of the default `MediatorMiddleware`, e.g. to insert a middleware before or after
    ///     `IParticipantInvoker`.
    /// </summary>
    public MediatorBuilder ConfigureMiddleware(Action<MiddlewareDefinition> configure)
    {
        return ConfigureMiddleware<MediatorMiddleware>(configure);
    }

    /// <summary>
    ///     Modifies the definition of the given mediator composite middleware.
    /// </summary>
    public MediatorBuilder ConfigureMiddleware<TMiddleware>(Action<MiddlewareDefinition> configure) where TMiddleware : Middleware<MediatorState>
    {
        Services.ConfigureMiddleware<TMiddleware>(Guard.AgainstNull(configure));

        return this;
    }

    /// <summary>
    ///     Registers a mediator composite middleware that may be invoked using `IMediator.SendAsync{TMiddleware}`.  Add
    ///     `IParticipantInvoker` to the definition for the participants to be invoked.
    /// </summary>
    public MediatorBuilder AddMiddleware<TMiddleware>(Action<MiddlewareDefinition> define) where TMiddleware : Middleware<MediatorState>
    {
        new MiddlewareBuilder(Services).AddMiddleware<TMiddleware>(Guard.AgainstNull(define));

        return this;
    }

    /// <summary>
    ///     Registers a single middleware (scoped) that may be used in the definition of a mediator composite middleware.
    /// </summary>
    public MediatorBuilder AddMiddleware<TService, TImplementation>() where TService : class, IMiddleware<MediatorState> where TImplementation : class, TService
    {
        new MiddlewareBuilder(Services).AddMiddleware<TService, TImplementation>();

        return this;
    }

    public IDictionary<Type, List<ParticipantDelegate>> GetDelegates()
    {
        return new ReadOnlyDictionary<Type, List<ParticipantDelegate>>(_delegates);
    }
}