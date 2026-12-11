using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Mediator;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public MediatorBuilder AddMediator(Action<MediatorOptions>? configureOptions = null)
        {
            var builder = new MediatorBuilder(Guard.AgainstNull(services));

            services.AddOptions();
            services.AddOptions<MediatorOptions>().Configure(options =>
            {
                configureOptions?.Invoke(options);
            });

            services.TryAddScoped<IMediator, Mediator>();
            services.AddSingleton<IParticipantDelegateProvider>(_ => new ParticipantDelegateProvider(builder.GetDelegates()));

            // Singleton: the participant method invokers are cached across scopes; participants are resolved from the
            // invocation's (scoped) service provider.
            services.TryAddSingleton<IParticipantInvoker, ParticipantInvoker>();

            services.AddMiddleware()
                .AddMiddleware<MediatorMiddleware>(definition =>
                {
                    if (!definition.Contains<IParticipantInvoker>())
                    {
                        definition.Add<IParticipantInvoker>();
                    }
                });

            return builder;
        }
    }
}
