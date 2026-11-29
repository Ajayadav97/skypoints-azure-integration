using Azure;
using Azure.Data.Tables;
using SkyPoints.Core;

namespace SkyPoints.Functions;

/// <summary>
/// Azure Table Storage implementation of <see cref="ITransactionStore"/>.
///
/// Idempotency: PartitionKey = eventId, RowKey = "txn". AddEntity fails with HTTP 409
/// if the entity already exists, so a redelivered message is detected without a
/// separate read (no race between "check" and "insert").
/// </summary>
public sealed class TableTransactionStore : ITransactionStore
{
    private const string RowKey = "txn";

    private readonly TableClient _table;
    private int _tableEnsured;

    public TableTransactionStore(TableServiceClient serviceClient, string tableName)
    {
        _table = serviceClient.GetTableClient(tableName);
    }

    public async Task<bool> TryAddAsync(PointsTransaction transaction, CancellationToken cancellationToken)
    {
        // CreateIfNotExists is idempotent, so a race here only costs an extra call.
        // The flag is set only after success, so a transient failure is retried next time.
        if (Volatile.Read(ref _tableEnsured) == 0)
        {
            await _table.CreateIfNotExistsAsync(cancellationToken);
            Volatile.Write(ref _tableEnsured, 1);
        }

        var entity = new TableEntity(transaction.EventId, RowKey)
        {
            ["PassengerId"] = transaction.PassengerId,
            ["EventType"] = transaction.EventType,
            ["Points"] = transaction.Points,
            ["SignedPoints"] = transaction.SignedPoints,
            ["FlightNumber"] = transaction.FlightNumber,
            ["Origin"] = transaction.Origin,
            ["Destination"] = transaction.Destination,
            ["EventDate"] = transaction.EventDate,
            ["ProcessedAt"] = transaction.ProcessedAt
        };

        try
        {
            await _table.AddEntityAsync(entity, cancellationToken);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status == 409)
        {
            return false;
        }
    }
}
