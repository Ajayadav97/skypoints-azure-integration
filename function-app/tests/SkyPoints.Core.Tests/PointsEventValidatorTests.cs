using SkyPoints.Core;
using Xunit;

namespace SkyPoints.Core.Tests;

public class PointsEventValidatorTests
{
    [Fact]
    public void Valid_event_has_no_errors()
    {
        Assert.Empty(PointsEventValidator.Validate(Samples.Valid(), Samples.Now));
    }

    [Fact]
    public void Null_event_is_rejected()
    {
        Assert.NotEmpty(PointsEventValidator.Validate(null, Samples.Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    [InlineData(PointsEventValidator.MaxPointsPerEvent + 1)]
    public void Out_of_range_points_are_rejected(int points)
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { Points = points }, Samples.Now);
        Assert.Contains(errors, e => e.StartsWith("points"));
    }

    [Fact]
    public void Missing_points_is_rejected()
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { Points = null }, Samples.Now);
        Assert.Contains("points is required.", errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_event_id_is_rejected(string? eventId)
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { EventId = eventId }, Samples.Now);
        Assert.Contains("eventId is required.", errors);
    }

    [Fact]
    public void Missing_passenger_id_is_rejected()
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { PassengerId = null }, Samples.Now);
        Assert.Contains("passengerId is required.", errors);
    }

    [Fact]
    public void Unknown_event_type_is_rejected()
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { EventType = "POINTS_GIFT" }, Samples.Now);
        Assert.Contains(errors, e => e.Contains("not supported"));
    }

    [Theory]
    [InlineData("del")]
    [InlineData("DELH")]
    [InlineData("D1L")]
    public void Bad_airport_code_is_rejected(string origin)
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { Origin = origin }, Samples.Now);
        Assert.Contains(errors, e => e.StartsWith("origin must be"));
    }

    [Fact]
    public void Same_origin_and_destination_is_rejected()
    {
        var errors = PointsEventValidator.Validate(
            Samples.Valid() with { Origin = "DEL", Destination = "DEL" }, Samples.Now);
        Assert.Contains("origin and destination must differ.", errors);
    }

    [Fact]
    public void Bad_flight_number_is_rejected()
    {
        var errors = PointsEventValidator.Validate(Samples.Valid() with { FlightNumber = "flight-302" }, Samples.Now);
        Assert.Contains("flightNumber format is invalid.", errors);
    }

    [Fact]
    public void Future_event_date_is_rejected()
    {
        var errors = PointsEventValidator.Validate(
            Samples.Valid() with { EventDate = Samples.Now.AddHours(1) }, Samples.Now);
        Assert.Contains("eventDate cannot be in the future.", errors);
    }

    [Fact]
    public void Small_clock_skew_is_allowed()
    {
        var errors = PointsEventValidator.Validate(
            Samples.Valid() with { EventDate = Samples.Now.AddMinutes(2) }, Samples.Now);
        Assert.Empty(errors);
    }

    [Fact]
    public void Optional_route_fields_may_be_omitted()
    {
        var evt = Samples.Valid() with { Origin = null, Destination = null, FlightNumber = null };
        Assert.Empty(PointsEventValidator.Validate(evt, Samples.Now));
    }
}
