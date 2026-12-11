using System.Reflection;
using System.Reflection.Emit;

namespace Shuttle.Mediator;

/// <summary>
///     Calls `IParticipant{T}.HandleAsync` on a participant without reflection once the dynamic method has been emitted.
/// </summary>
internal class ParticipantMethodInvoker
{
    private readonly HandleAsync _invoker;

    public ParticipantMethodInvoker(MethodInfo methodInfo)
    {
        var dynamicMethod = new DynamicMethod(string.Empty, typeof(Task), [typeof(object), typeof(object), typeof(CancellationToken)], GetType().Module);

        var il = dynamicMethod.GetILGenerator();

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_2);

        il.EmitCall(OpCodes.Callvirt, methodInfo, null);
        il.Emit(OpCodes.Ret);

        _invoker = (HandleAsync)dynamicMethod.CreateDelegate(typeof(HandleAsync));
    }

    public Task InvokeAsync(object participant, object message, CancellationToken cancellationToken)
    {
        return _invoker.Invoke(participant, message, cancellationToken);
    }

    private delegate Task HandleAsync(object participant, object message, CancellationToken cancellationToken);
}
