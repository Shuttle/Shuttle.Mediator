using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;

namespace Shuttle.Mediator.OpenTelemetry;

public static class MediatorBuilderExtensions
{
    extension(MediatorBuilder mediatorBuilder)
    {
        public MediatorBuilder AddOpenTelemetry()
        {
            var services = Guard.AgainstNull(mediatorBuilder).Services;

            services.AddOptions<MediatorOptions>().Configure(options =>
            {
                options.AddOpenTelemetryMetrics();
                options.AddOpenTelemetryTracing();
            });

            return mediatorBuilder;
        }
    }
}