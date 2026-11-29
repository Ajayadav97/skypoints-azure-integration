using System.Collections.Concurrent;
using SkyPoints.Core;

namespace SkyPoints.Core.Tests;

internal sealed class InMemoryTransactionStore : ITransactionStore
{
    public ConcurrentDictionary<string, PointsTransaction> Items { get; } = new();

    public Task<bool> TryAddAsync(PointsTransaction transaction, CancellationToken cancellationToken) =>
        Task.FromResult(Items.TryAdd(transaction.EventId, transaction));
}

internal sealed class ThrowingTransactionStore : ITransactionStore
{
    public Task<bool> TryAddAsync(PointsTransaction transaction, CancellationToken cancellationToken) =>
        throw new TimeoutException("Simulated storage outage.");
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal static class Samples
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    public static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sample-data", fileName));

    public static PointsEvent Valid() => new()
    {
        EventId = "AJ-EVT-10001",
        PassengerId = "AJ-PAX-1001",
        Airline = "AJ Airlines",
        FlightNumber = "AJ302",
        Origin = "DEL",
        Destination = "LHR",
        Points = 1500,
        EventType = EventTypes.PointsCredit,
        EventDate = new DateTimeOffset(2026, 11, 11, 10, 30, 0, TimeSpan.Zero)
    };
}
