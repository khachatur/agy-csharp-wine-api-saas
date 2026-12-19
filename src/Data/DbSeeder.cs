using System.Diagnostics;
using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace WineApi.Data;

public static class DbSeeder
{
    public const int DefaultBatchSize = 1000;
    private const string CsvConfigKey = "WineData:CsvPath";

    public static async Task SeedAsync(
        WineDbContext dbContext,
        IConfiguration configuration,
        string contentRootPath,
        ILogger logger,
        int batchSize = DefaultBatchSize,
        CancellationToken cancellationToken = default)
    {
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be positive.");
        }

        if (await dbContext.Wines.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Wines table already contains records; skipping CSV seed.");
            return;
        }

        var csvPath = ResolveCsvPath(configuration, contentRootPath);
        if (csvPath is null)
        {
            logger.LogWarning(
                "Wine CSV dataset not found relative to content root '{ContentRootPath}'. Skipping seed.",
                contentRootPath);
            return;
        }

        logger.LogInformation("Starting batched wine CSV import from '{CsvPath}' (batch size: {BatchSize}).", csvPath, batchSize);

        var stopwatch = Stopwatch.StartNew();
        var totalImported = 0;
        var batch = new List<Wine>(batchSize);
        var previousAutoDetectChanges = dbContext.ChangeTracker.AutoDetectChangesEnabled;

        await using IDbContextTransaction? transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

            using var reader = new StreamReader(csvPath);
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true
            };

            using var csv = new CsvReader(reader, config);
            if (!await csv.ReadAsync() || !csv.ReadHeader())
            {
                logger.LogWarning("Wine CSV dataset '{CsvPath}' is empty.", csvPath);
                return;
            }

            while (await csv.ReadAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();

                batch.Add(new Wine
                {
                    Id = csv.GetField<int>(0),
                    Name = (csv.GetField(1) ?? string.Empty).Trim(),
                    Grape = NormalizeNullable(csv.GetField(2)),
                    Region = (csv.GetField(3) ?? string.Empty).Trim(),
                    Variety = (csv.GetField(4) ?? string.Empty).Trim(),
                    Rating = csv.GetField<double>(5),
                    Notes = NormalizeNullable(csv.GetField(6))
                });

                if (batch.Count >= batchSize)
                {
                    dbContext.Wines.AddRange(batch);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    dbContext.ChangeTracker.Clear();
                    totalImported += batch.Count;
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
            {
                dbContext.Wines.AddRange(batch);
                await dbContext.SaveChangesAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                totalImported += batch.Count;
                batch.Clear();
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            stopwatch.Stop();
            logger.LogInformation(
                "Completed wine CSV import: {TotalImported} records in {ElapsedMs} ms.",
                totalImported,
                stopwatch.ElapsedMilliseconds);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetectChanges;
        }
    }

    private static string? ResolveCsvPath(IConfiguration configuration, string contentRootPath)
    {
        var configuredPath = configuration[CsvConfigKey];
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            var resolved = Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.GetFullPath(Path.Combine(contentRootPath, configuredPath));

            if (!File.Exists(resolved))
            {
                throw new FileNotFoundException(
                    $"Configured wine CSV file ('{CsvConfigKey}') was not found.",
                    resolved);
            }

            return resolved;
        }

        string[] candidates =
        [
            Path.Combine(contentRootPath, "data", "wine-ratings.csv"),
            Path.GetFullPath(Path.Combine(contentRootPath, "..", "data", "wine-ratings.csv")),
            Path.Combine(AppContext.BaseDirectory, "data", "wine-ratings.csv")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    private static string? NormalizeNullable(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
