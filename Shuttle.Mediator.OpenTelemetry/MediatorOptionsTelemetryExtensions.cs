using System.Diagnostics;
using System.Runtime.CompilerServices;
using Shuttle.Contract;

namespace Shuttle.Mediator.OpenTelemetry;

public static class MediatorOptionsTelemetryExtensions
{
    private static KeyValuePair<string, object?> MessageTag(SendEventArgs eventArgs)
    {
        var messageType = eventArgs.Message.GetType();

        return new("mediator.message.type", messageType.FullName ?? messageType.Name);
    }

    extension(MediatorOptions mediatorOptions)
    {
        /// <summary>
        ///     Subscribes to `Sending`/`Sent` on `MediatorOptions` and records them against the `Shuttle.Mediator`
        ///     meter. Call once per `MediatorOptions` instance (see `MediatorBuilder.AddOpenTelemetry()`).
        /// </summary>
        public void AddOpenTelemetryMetrics()
        {
            Guard.AgainstNull(mediatorOptions);

            var meter = MediatorTelemetry.Meter;

            var sendsStarted = meter.CreateCounter<long>("mediator.sends.started", "{send}", "Number of message sends started.");
            var sendsCompleted = meter.CreateCounter<long>("mediator.sends.completed", "{send}", "Number of message sends that completed successfully.");
            var sendDuration = meter.CreateHistogram<double>("mediator.send.duration", "ms", "Duration of a message send, from Sending to Sent.");

            // Keyed on the `SendEventArgs` instance - `Mediator.SendAsync` creates exactly one per call and
            // passes the same instance to both `Sending` and `Sent`, so it doubles as a correlation key. A
            // `ConditionalWeakTable` (rather than a `ConcurrentDictionary`) means a send that never reaches
            // `Sent` - a participant threw, and `MediatorOptions` has no "failed" event to tell us - doesn't
            // leak an entry; it is collected along with the `SendEventArgs` once the caller's `SendAsync` call
            // unwinds.
            var sendStartTimestamps = new ConditionalWeakTable<SendEventArgs, StrongBox<long>>();

            mediatorOptions.Sending += (eventArgs, _) =>
            {
                sendStartTimestamps.Add(eventArgs, new(Stopwatch.GetTimestamp()));
                sendsStarted.Add(1, MessageTag(eventArgs));

                return Task.CompletedTask;
            };

            mediatorOptions.Sent += (eventArgs, _) =>
            {
                sendsCompleted.Add(1, MessageTag(eventArgs));

                if (sendStartTimestamps.TryGetValue(eventArgs, out var start))
                {
                    sendStartTimestamps.Remove(eventArgs);

                    sendDuration.Record(Stopwatch.GetElapsedTime(start.Value).TotalMilliseconds, MessageTag(eventArgs));
                }

                return Task.CompletedTask;
            };
        }

        /// <summary>
        ///     Subscribes to `Sending`/`Sent` on `MediatorOptions` and wraps every message send in an `Activity`
        ///     from the `Shuttle.Mediator` activity source. Call once per `MediatorOptions` instance (see
        ///     `MediatorBuilder.AddOpenTelemetry()`).
        /// </summary>
        /// <remarks>
        ///     `MediatorOptions` does not expose a "send failed" event, so if a participant throws, `Sent` never
        ///     fires and the `Activity` for that send is never stopped - it will not appear in an exporter. It does
        ///     not leak: the `Activity` is only reachable through this table, so both are collected once the
        ///     caller's `SendAsync` call unwinds and the `SendEventArgs` goes out of scope.
        /// </remarks>
        public void AddOpenTelemetryTracing()
        {
            Guard.AgainstNull(mediatorOptions);

            var activities = new ConditionalWeakTable<SendEventArgs, Activity>();

            mediatorOptions.Sending += (eventArgs, _) =>
            {
                var messageType = eventArgs.Message.GetType();
                var activity = MediatorTelemetry.ActivitySource.StartActivity(messageType.Name);

                if (activity == null)
                {
                    return Task.CompletedTask;
                }

                activity.SetTag("mediator.message.type", messageType.FullName ?? messageType.Name);

                activities.Add(eventArgs, activity);

                return Task.CompletedTask;
            };

            mediatorOptions.Sent += (eventArgs, _) =>
            {
                if (activities.TryGetValue(eventArgs, out var activity))
                {
                    activities.Remove(eventArgs);

                    activity.Dispose();
                }

                return Task.CompletedTask;
            };
        }
    }
}