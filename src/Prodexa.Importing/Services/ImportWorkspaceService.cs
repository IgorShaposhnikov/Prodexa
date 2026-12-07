using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Prodexa.Core.Importing;
using Prodexa.Importing.Models;
using Prodexa.Persistence;

namespace Prodexa.Importing.Services;

/// <summary>
/// Manages registered sources and CSV execution history in independent database scopes.
/// </summary>
public sealed class ImportWorkspaceService(IServiceScopeFactory scopes)
{
    /// <summary>
    /// Includes previously used source namespaces without requiring a migration of their identity keys.
    /// </summary>
    public async Task<IReadOnlyList<ImportSourceInfo>> ListSourcesAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ProdexaDbContext>();
        var registrations = await context.ImportSources.AsNoTracking().ToListAsync(cancellationToken);
        var existing = await context.SourceRecords.Select(item => item.SourceSystem)
            .Union(context.CsvMappingProfiles.Select(item => item.SourceSystem)).ToListAsync(cancellationToken);
        var result = registrations.ToDictionary(item => item.Id, item => new ImportSourceInfo(item.Id, item.Name), StringComparer.Ordinal);

        foreach (var id in existing)
        {
            result.TryAdd(id, new ImportSourceInfo(id, id));
        }

        return result.Values.OrderBy(item => item.Name, StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Registers a stable source namespace without modifying existing records or mappings.
    /// </summary>
    public async Task<ImportSourceInfo> RegisterAsync(ImportSourceInfo source, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(source.Id) || source.Id.Length > 100 || source.Id != source.Id.Trim()
            || string.IsNullOrWhiteSpace(source.Name) || source.Name.Length > 200)
        {
            throw new ImportValidationException("Specify a source ID (1–100 characters) and name (1–200 characters).");
        }

        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ProdexaDbContext>();
        context.ImportSources.Add(new ImportSource { Id = source.Id, Name = source.Name.Trim(), CreatedAt = DateTimeOffset.UtcNow });

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ImportConflictException($"Source '{source.Id}' already exists.");
        }

        return new ImportSourceInfo(source.Id, source.Name.Trim());
    }

    /// <summary>
    /// Returns the latest executions for one source, independently of source record revisions.
    /// </summary>
    public async Task<List<CsvImportRun>> GetHistoryAsync(string sourceSystem, int offset, int limit, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ProdexaDbContext>();

        return await context.CsvImportRuns.AsNoTracking().Where(item => item.SourceSystem == sourceSystem)
            .OrderByDescending(item => item.StartedAt).ThenBy(item => item.Id)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Records the start of an execution before any manufacturing batches are committed.
    /// </summary>
    public async Task<string> StartAsync(CsvMappingDefinition profile, string datasetId, string fileName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(datasetId) || datasetId.Length > 100)
        {
            throw new ImportValidationException("datasetId must contain between 1 and 100 characters.");
        }

        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        var run = new CsvImportRun
        {
            Id = Guid.NewGuid().ToString("N"),
            SourceSystem = profile.SourceSystem,
            MappingId = profile.Id,
            MappingDefinitionJson = System.Text.Json.JsonSerializer.Serialize(profile, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            DatasetId = datasetId,
            FileName = name[..Math.Min(name.Length, 255)],
            StartedAt = DateTimeOffset.UtcNow,
            Status = "Running"
        };

        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ProdexaDbContext>();
        context.CsvImportRuns.Add(run);
        await context.SaveChangesAsync(cancellationToken);
        return run.Id;
    }

    /// <summary>
    /// Records the outcome using a fresh context even after a failed import transaction.
    /// Failure counters are deliberately unknown because earlier batches may have committed.
    /// </summary>
    public async Task FinishAsync(string id, CsvMappingImportResult? result, string? error, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ProdexaDbContext>();
        var run = await context.CsvImportRuns.SingleAsync(item => item.Id == id, cancellationToken);

        run.FinishedAt = DateTimeOffset.UtcNow;
        run.Status = result is null ? "Failed" : "Completed";
        run.Error = error is null ? null : error[..Math.Min(error.Length, 1000)];
        run.RowsScanned = result?.RowsScanned;
        run.FilteredRows = result?.FilteredRows;
        run.ImportedCount = result?.ImportedCount;
        run.SkippedCount = result?.SkippedCount;

        await context.SaveChangesAsync(cancellationToken);
    }
}
