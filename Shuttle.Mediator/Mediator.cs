using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Mediator;

public class Mediator(IOptions<MediatorOptions> mediatorOptions, IServiceProvider serviceProvider) : IMediator
{
    public async Task<bool> SendAsync<TMiddleware>(object message, CancellationToken cancellationToken = default) where TMiddleware : Middleware<MediatorState>
    {
        Guard.AgainstNull(message);

        var options = Guard.AgainstNull(Guard.AgainstNull(mediatorOptions).Value);
        var middleware = Guard.AgainstNull(serviceProvider).GetService<TMiddleware>() ?? throw new InvalidOperationException(string.Format(Resources.MediatorMiddlewareNotRegisteredException, typeof(TMiddleware).FullName));
        var sendEventArgs = new SendEventArgs(message);

        await options.Sending.InvokeAsync(sendEventArgs, cancellationToken).ConfigureAwait(false);

        sendEventArgs.Completed = await middleware.InvokeAsync(new(message), cancellationToken).ConfigureAwait(false);

        await options.Sent.InvokeAsync(sendEventArgs, cancellationToken).ConfigureAwait(false);

        return sendEventArgs.Completed;
    }
}
