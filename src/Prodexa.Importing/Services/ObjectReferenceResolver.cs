using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Prodexa.Core.Objects;
using Prodexa.Importing.Models;
using Prodexa.Persistence;

namespace Prodexa.Importing.Services;

/// <summary>
/// Resolves explicit external object identifiers within an import batch.
/// Alias definitions are immutable; only successful lookups are cached.
/// </summary>
internal sealed class ObjectReferenceResolver(ProdexaDbContext context)
{
    private readonly Dictionary<(string SourceSystem, string ExternalId), string> _resolved = new();

    /// <summary>
    /// Restricts external resolution to actual canonical object foreign keys.
    /// </summary>
    public static bool IsReferenceField(string target, string field)
    {
        return target switch
        {
            nameof(ObjectRelation) => field is "fromObjectId" or "toObjectId",
            nameof(ObjectParameter) => field == "objectId",
            _ => false
        };
    }

    /// <summary>
    /// Validates explicit bindings before hashing or replaying a record.
    /// </summary>
    public static void Validate(ImportRecordRequest record)
    {
        if (record.ObjectReferences is not { Count: > 0 })
            return;

        var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in record.Data.EnumerateObject())
        {
            if (!fields.Add(property.Name))
            {
                throw new ImportValidationException("Data with external references must not contain duplicate property names.");
            }
        }

        foreach (var (field, sourceSystem) in record.ObjectReferences)
        {
            if (!IsReferenceField(record.RecordType, field))
            {
                throw new ImportValidationException($"Field '{field}' cannot resolve an external object identifier.");
            }

            if (string.IsNullOrWhiteSpace(sourceSystem) || sourceSystem.Length > 100)
            {
                throw new ImportValidationException($"Invalid external source namespace for '{field}'.");
            }

            if (!record.Data.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String)
            {
                throw new ImportValidationException($"External object reference '{field}' must be a string.");
            }

            var externalId = value.GetString();

            if (string.IsNullOrWhiteSpace(externalId) || externalId.Length > 100)
            {
                throw new ImportValidationException($"Invalid external object identifier for '{field}'.");
            }
        }
    }

    /// <summary>
    /// Replaces only explicitly bound fields with canonical IDs.
    /// The original record is retained for provenance and idempotency checks.
    /// </summary>
    public async Task<JsonElement> ResolveAsync(ImportRecordRequest record, CancellationToken cancellationToken)
    {
        if (record.ObjectReferences is not { Count: > 0 })
            return record.Data;

        var data = record.Data.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);

        foreach (var (field, sourceSystem) in record.ObjectReferences)
        {
            var externalId = data[field].GetString()!;
            var key = (sourceSystem, externalId);

            if (!_resolved.TryGetValue(key, out var objectId))
            {
                var pending = context.ObjectAliases.Local.FirstOrDefault(item => item.SourceSystem == sourceSystem && item.ExternalId == externalId);

                objectId = pending?.ObjectId ?? await context.ObjectAliases.AsNoTracking()
                    .Where(item => item.SourceSystem == sourceSystem && item.ExternalId == externalId)
                    .Select(item => item.ObjectId).SingleOrDefaultAsync(cancellationToken);

                if (objectId is null)
                {
                    throw new ImportValidationException($"External object '{sourceSystem}/{externalId}' has no registered alias.");
                }

                _resolved.Add(key, objectId);
            }

            data[field] = JsonSerializer.SerializeToElement(objectId);
        }

        return JsonSerializer.SerializeToElement(data);
    }
}
