using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using SkyPoints.Core;

namespace SkyPoints.Functions;

/// <summary>
/// Service Bus queue-triggered function for the aj-points-events queue.
///
/// Settlement rules (AutoCompleteMessages = false, settled explicitly):
///   Processed / Duplicate  -> Complete
///   Invalid (poison)       -> Dead-letter immediately with a reason
///   Transient exception    -> rethrow; Service Bus redelivers and dead-letters
///                             after the queue's MaxDeliveryCount
/// </summary>
public sealed class ProcessPointsEvent
{
    private readonly PointsEventProcessor _processor;
    private readonly ILogger<ProcessPointsEvent> _logger;

    public ProcessPointsEvent(PointsEventProcessor processor, ILogger<ProcessPointsEvent> logger)
    {
        _processor = processor;
        _logger = logger;
    }

    [Function(nameof(ProcessPointsEvent))]
    public async Task Run(
        [ServiceBusTrigger("%ServiceBusQueueName%", Connection = "ServiceBusConnection", AutoCompleteMessages = false)]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions,
        CancellationToken cancellationToken)
    {
        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["MessageId"] = message.MessageId,
            ["DeliveryCount"] = message.DeliveryCount
        });

        var result = await _processor.ProcessAsync(message.Body.ToString(), cancellationToken);

        switch (result.Outcome)
        {
            case ProcessingOutcome.Processed:
                _logger.LogInformation("SkyPoints event {EventId} processed.", result.EventId);
                await messageActions.CompleteMessageAsync(message, cancellationToken);
                break;

            case ProcessingOutcome.Duplicate:
                _logger.LogWarning("SkyPoints event {EventId} already processed; completing duplicate.", result.EventId);
                await messageActions.CompleteMessageAsync(message, cancellationToken);
                break;

            case ProcessingOutcome.Invalid:
                var description = string.Join(" ", result.Errors);
                _logger.LogError("SkyPoints event {EventId} rejected: {Errors}", result.EventId ?? "(unknown)", description);
                await messageActions.DeadLetterMessageAsync(
                    message,
                    deadLetterReason: "ValidationFailed",
                    deadLetterErrorDescription: Truncate(description, 4000),
                    cancellationToken: cancellationToken);
                break;

            default:
                throw new InvalidOperationException($"Unhandled outcome {result.Outcome}.");
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
