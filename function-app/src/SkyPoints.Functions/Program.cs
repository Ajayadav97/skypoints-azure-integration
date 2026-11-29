using Azure.Data.Tables;
using Azure.Identity;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SkyPoints.Core;
using SkyPoints.Functions;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices((context, services) =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        services.AddSingleton(TimeProvider.System);

        services.AddSingleton(_ =>
        {
            var config = context.Configuration;

            // Local development: a connection string (e.g. Azurite "UseDevelopmentStorage=true").
            // Azure: the Function App's managed identity + the table endpoint URI. No keys.
            var connectionString = config["TransactionStore:ConnectionString"];
            if (!string.IsNullOrWhiteSpace(connectionString))
                return new TableServiceClient(connectionString);

            var endpoint = config["TransactionStore:Endpoint"]
                ?? throw new InvalidOperationException(
                    "Set TransactionStore__Endpoint (e.g. https://<account>.table.core.windows.net) " +
                    "or TransactionStore__ConnectionString for local development.");

            return new TableServiceClient(new Uri(endpoint), new DefaultAzureCredential());
        });

        services.AddSingleton<ITransactionStore>(sp =>
        {
            var tableName = context.Configuration["TransactionStore:TableName"] ?? "PointsTransactions";
            return new TableTransactionStore(sp.GetRequiredService<TableServiceClient>(), tableName);
        });

        services.AddSingleton<PointsEventProcessor>();
    })
    .Build();

host.Run();
