using Shuttle.Contract;

namespace Shuttle.Mediator;

public class SendEventArgs(object message) : EventArgs
{
    public object Message { get; } = Guard.AgainstNull(message);

    /// <summary>
    ///     `true` when all middleware has been invoked; `false` when a middleware aborted the invocation (or, during
    ///     `Sending`, when the invocation has not yet taken place).
    /// </summary>
    public bool Completed { get; internal set; }
}
