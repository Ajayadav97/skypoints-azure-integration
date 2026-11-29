namespace SkyPoints.Core;

/// <summary>A processed, persisted loyalty transaction.</summary>
public sealed record PointsTransaction(
    string EventId,
    string PassengerId,
    string EventType,
    int Points,
    int SignedPoints,
    string? FlightNumber,
    string? Origin,
    string? Destination,
    DateTimeOffset EventDate,
    DateTimeOffset ProcessedAt);

/// <summary>Persistence abstraction so the processor can be unit tested.</summary>
public interface ITransactionStore
{
    /// <summary>
    /// Inserts the transaction if no transaction with the same EventId exists.
    /// Returns false when it already exists (duplicate delivery).
    /// </summary>
    Task<bool> TryAddAsync(PointsTransaction transaction, CancellationToken cancellationToken);
}
