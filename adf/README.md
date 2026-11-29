# Azure Data Factory – daily batch path

Ingests a daily AJ Airlines CSV from Blob Storage, applies the same business rules as the Function, and loads valid rows into the same `PointsTransactions` table used by the real-time path.

```text
points-batch/incoming/daily-points-batch.csv
        │
        ▼
df_validate_points (Mapping Data Flow)
   ├── valid   → derive PartitionKey=eventId, RowKey='txn', SignedPoints → points-batch/curated/<date>/
   └── invalid → add rejectReason                                    → points-batch/rejected/<date>/
        │
        ▼
Copy activity → Azure Table (merge on PartitionKey/RowKey, so re-runs are idempotent)
```

## Files

| Path | What it is |
|---|---|
| `linkedService/ls_blob_skypoints.json` | Blob storage, managed-identity auth |
| `linkedService/ls_table_skypoints.json` | Table storage, managed-identity auth |
| `dataset/ds_points_csv.json` | Parameterised CSV dataset (container / folder / file) |
| `dataset/ds_points_table.json` | `PointsTransactions` table |
| `dataflow/df_validate_points.json` | Validation + enrichment data flow |
| `pipeline/pl_daily_points_batch.json` | Data flow → Copy pipeline |
| `trigger/tr_daily_0200_ist.json` | Daily 02:00 IST schedule (created stopped) |

Test input: [`../sample-data/daily-points-batch.csv`](../sample-data/daily-points-batch.csv). It has 3 valid rows and 3 rows that should be rejected: negative points, a missing passengerId, and an unsupported eventType.

## How to import

1. Create a Data Factory and enable its system-assigned managed identity.
2. Grant the factory **Storage Blob Data Contributor** and **Storage Table Data Contributor** on the SkyPoints storage account.
3. Create the `points-batch` container and upload the sample CSV to `incoming/`.
4. Replace `REPLACE-WITH-STORAGE-ACCOUNT` in both linked services.
5. Connect the factory to this Git repo (ADF Studio → Manage → Git configuration, root folder `/adf`), or create each item in ADF Studio and paste the JSON in.
6. Debug-run `pl_daily_points_batch`, then check the `curated/` and `rejected/` folders and the table.

## Status

**Definitions written; not yet imported or run in Azure.** The data flow script was hand-written and may need small adjustments in ADF Studio.

Known limitation: CSV values land in the table as strings unless the Copy activity's mapping sets types explicitly. The Function writes `Points` and `SignedPoints` as Int32.
