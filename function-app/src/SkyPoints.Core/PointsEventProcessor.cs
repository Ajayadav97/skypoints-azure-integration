using System.Text.Json;

namespace SkyPoints.Core;

public enum ProcessingOutcome
{
    /// <summary>New event stored. Complete the message.</summary>
    Processed,

    /// <summary>Event was already stored (at-least-once redelivery). Complete the message.</summary>
    Duplicate,

    /// <summary>Message can never succeed. Dead-letter it.</summary>
    Invalid
}

public sealed record ProcessingResult(ProcessingOutcome Outcome, string? EventId, IReadOnlyList<string> Errors)
{
    public static ProcessingResult Invalid(string? eventId, IReadOnlyList<string> errors) =>
        new(ProcessingOutcome.Invalid, eventId, errors);
}

/// <summary>
/// Core processing logic: deserialize, validate, map, and store idempotently.
/// Transient failures (e.g. storage unavailable) are NOT caught here; they bubble up so
/// Service Bus retries the message and eventually dead-letters it after MaxDeliveryCount.
/// </summary>
public sealed class PointsEventProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ITransactionStore _store;
    private readonly TimeProvider _time;

    public PointsEventProcessor(ITransactionStore store, TimeProvider time)
    {
        _store = store;
        _time = time;
    }

    public async Task<ProcessingResult> ProcessAsync(string messageBody, CancellationToken cancellationToken)
    {
        PointsEvent? evt;
        try
        {
            evt = JsonSerializer.Deserialize<PointsEvent>(messageBody, JsonOptions);
        }
        catch (JsonException ex)
        {
            return ProcessingResult.Invalid(null, [$"Malformed JSON: {ex.Message}"]);
        }

        var now = _time.GetUtcNow();
        var errors = PointsEventValidator.Validate(evt, now);
        if (errors.Count > 0)
            return ProcessingResult.Invalid(evt?.EventId, errors);

        var transaction = Map(evt!, now);
        var inserted = await _store.TryAddAsync(transaction, cancellationToken);

        return new ProcessingResult(
            inserted ? ProcessingOutcome.Processed : ProcessingOutcome.Duplicate,
            transaction.EventId,
            []);
    }

    internal static PointsTransaction Map(PointsEvent evt, DateTimeOffset processedAt)
    {
        var points = evt.Points!.Value;
        var signed = evt.EventType == EventTypes.PointsDebit ? -points : points;

        return new PointsTransaction(
            EventId: evt.EventId!.Trim(),
            PassengerId: evt.PassengerId!.Trim(),
            EventType: evt.EventType!,
            Points: points,
            SignedPoints: signed,
            FlightNumber: evt.FlightNumber,
            Origin: evt.Origin,
            Destination: evt.Destination,
            EventDate: evt.EventDate!.Value,
            ProcessedAt: processedAt);
    }
}
