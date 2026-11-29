using System.Text.Json.Serialization;

namespace SkyPoints.Core;

/// <summary>
/// A loyalty-points event as published by the Logic App to the Service Bus queue.
/// Matches the schema in sample-data/valid-points-event.json.
/// </summary>
public sealed record PointsEvent
{
    [JsonPropertyName("eventId")] public string? EventId { get; init; }
    [JsonPropertyName("passengerId")] public string? PassengerId { get; init; }
    [JsonPropertyName("airline")] public string? Airline { get; init; }
    [JsonPropertyName("flightNumber")] public string? FlightNumber { get; init; }
    [JsonPropertyName("origin")] public string? Origin { get; init; }
    [JsonPropertyName("destination")] public string? Destination { get; init; }
    [JsonPropertyName("points")] public int? Points { get; init; }
    [JsonPropertyName("eventType")] public string? EventType { get; init; }
    [JsonPropertyName("eventDate")] public DateTimeOffset? EventDate { get; init; }
}

public static class EventTypes
{
    public const string PointsCredit = "POINTS_CREDIT";
    public const string PointsDebit = "POINTS_DEBIT";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string>(StringComparer.Ordinal) { PointsCredit, PointsDebit };
}
