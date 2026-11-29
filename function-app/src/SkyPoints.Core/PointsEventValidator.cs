using System.Text.RegularExpressions;

namespace SkyPoints.Core;

/// <summary>
/// Business-rule validation applied by the Function. The Logic App performs a first,
/// lightweight check (schema + points &gt; 0); this is the authoritative check.
/// </summary>
public static partial class PointsEventValidator
{
    /// <summary>Upper bound for a single event, to catch obviously wrong values.</summary>
    public const int MaxPointsPerEvent = 100_000;

    /// <summary>How far in the future an event date may be (clock skew allowance).</summary>
    public static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IataAirportCode();

    [GeneratedRegex("^[A-Z0-9]{2}[0-9]{1,4}$")]
    private static partial Regex FlightNumberFormat();

    public static IReadOnlyList<string> Validate(PointsEvent? evt, DateTimeOffset utcNow)
    {
        var errors = new List<string>();

        if (evt is null)
        {
            errors.Add("Message body is empty or not a JSON object.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(evt.EventId))
            errors.Add("eventId is required.");

        if (string.IsNullOrWhiteSpace(evt.PassengerId))
            errors.Add("passengerId is required.");

        if (evt.Points is null)
            errors.Add("points is required.");
        else if (evt.Points <= 0)
            errors.Add("points must be greater than zero.");
        else if (evt.Points > MaxPointsPerEvent)
            errors.Add($"points must not exceed {MaxPointsPerEvent}.");

        if (string.IsNullOrWhiteSpace(evt.EventType))
            errors.Add("eventType is required.");
        else if (!EventTypes.All.Contains(evt.EventType))
            errors.Add($"eventType '{evt.EventType}' is not supported.");

        if (evt.Origin is not null && !IataAirportCode().IsMatch(evt.Origin))
            errors.Add("origin must be a 3-letter uppercase IATA code.");

        if (evt.Destination is not null && !IataAirportCode().IsMatch(evt.Destination))
            errors.Add("destination must be a 3-letter uppercase IATA code.");

        if (evt.Origin is not null && evt.Origin == evt.Destination)
            errors.Add("origin and destination must differ.");

        if (evt.FlightNumber is not null && !FlightNumberFormat().IsMatch(evt.FlightNumber))
            errors.Add("flightNumber format is invalid.");

        if (evt.EventDate is null)
            errors.Add("eventDate is required.");
        else if (evt.EventDate > utcNow + MaxFutureSkew)
            errors.Add("eventDate cannot be in the future.");

        return errors;
    }
}
