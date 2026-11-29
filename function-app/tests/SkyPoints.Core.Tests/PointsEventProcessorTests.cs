using System.Text.Json;
using SkyPoints.Core;
using Xunit;

namespace SkyPoints.Core.Tests;

public class PointsEventProcessorTests
{
    private readonly InMemoryTransactionStore _store = new();
    private readonly PointsEventProcessor _processor;

    public PointsEventProcessorTests()
    {
        _processor = new PointsEventProcessor(_store, new FixedTimeProvider(Samples.Now));
    }

    [Fact]
    public async Task Valid_sample_file_is_processed_and_stored()
    {
        var result = await _processor.ProcessAsync(Samples.Read("valid-points-event.json"), CancellationToken.None);

        Assert.Equal(ProcessingOutcome.Processed, result.Outcome);
        Assert.Equal("AJ-EVT-10001", result.EventId);

        var stored = Assert.Single(_store.Items).Value;
        Assert.Equal("AJ-PAX-1001", stored.PassengerId);
        Assert.Equal(1500, stored.SignedPoints);
        Assert.Equal(Samples.Now, stored.ProcessedAt);
    }

    [Fact]
    public async Task Invalid_sample_file_is_rejected_and_not_stored()
    {
        var result = await _processor.ProcessAsync(Samples.Read("invalid-points-event.json"), CancellationToken.None);

        Assert.Equal(ProcessingOutcome.Invalid, result.Outcome);
        Assert.Equal("AJ-EVT-10002", result.EventId);
        Assert.Contains("points must be greater than zero.", result.Errors);
        Assert.Empty(_store.Items);
    }

    [Fact]
    public async Task Redelivered_message_is_reported_as_duplicate()
    {
        var body = Samples.Read("valid-points-event.json");

        var first = await _processor.ProcessAsync(body, CancellationToken.None);
        var second = await _processor.ProcessAsync(body, CancellationToken.None);

        Assert.Equal(ProcessingOutcome.Processed, first.Outcome);
        Assert.Equal(ProcessingOutcome.Duplicate, second.Outcome);
        Assert.Single(_store.Items);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"points\": \"lots\"}")]
    [InlineData("")]
    public async Task Malformed_json_is_invalid(string body)
    {
        var result = await _processor.ProcessAsync(body, CancellationToken.None);
        Assert.Equal(ProcessingOutcome.Invalid, result.Outcome);
        Assert.Empty(_store.Items);
    }

    [Fact]
    public async Task Json_null_is_invalid()
    {
        var result = await _processor.ProcessAsync("null", CancellationToken.None);
        Assert.Equal(ProcessingOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public async Task Debit_is_stored_with_negative_signed_points()
    {
        var evt = Samples.Valid() with { EventId = "AJ-EVT-20001", EventType = EventTypes.PointsDebit, Points = 700 };

        var result = await _processor.ProcessAsync(JsonSerializer.Serialize(evt), CancellationToken.None);

        Assert.Equal(ProcessingOutcome.Processed, result.Outcome);
        Assert.Equal(-700, _store.Items["AJ-EVT-20001"].SignedPoints);
        Assert.Equal(700, _store.Items["AJ-EVT-20001"].Points);
    }

    [Fact]
    public async Task Property_names_are_case_insensitive()
    {
        var body = Samples.Read("valid-points-event.json").Replace("\"eventId\"", "\"EventID\"");
        var result = await _processor.ProcessAsync(body, CancellationToken.None);
        Assert.Equal(ProcessingOutcome.Processed, result.Outcome);
    }

    [Fact]
    public async Task Storage_failure_bubbles_up_so_service_bus_retries()
    {
        var processor = new PointsEventProcessor(new ThrowingTransactionStore(), new FixedTimeProvider(Samples.Now));

        await Assert.ThrowsAsync<TimeoutException>(() =>
            processor.ProcessAsync(Samples.Read("valid-points-event.json"), CancellationToken.None));
    }

    [Fact]
    public void Map_trims_identifiers()
    {
        var tx = PointsEventProcessor.Map(
            Samples.Valid() with { EventId = "  AJ-EVT-1 ", PassengerId = " AJ-PAX-1 " }, Samples.Now);

        Assert.Equal("AJ-EVT-1", tx.EventId);
        Assert.Equal("AJ-PAX-1", tx.PassengerId);
    }
}
