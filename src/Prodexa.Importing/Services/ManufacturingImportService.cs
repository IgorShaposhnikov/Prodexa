using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Prodexa.Core.Importing;
using Prodexa.Core.Materials;
using Prodexa.Core.Objects;
using Prodexa.Core.Production;
using Prodexa.Core.Resources;
using Prodexa.Importing.Models;
using Prodexa.Persistence;

namespace Prodexa.Importing.Services;

/// <summary>
/// Imports source revisions and canonical manufacturing records in an atomic PostgreSQL transaction.
/// </summary>
public sealed class ManufacturingImportService(ProdexaDbContext context)
{
    private readonly JsonSerializerOptions _serializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    /// <summary>
    /// Inserts new source revisions, skips identical replays, and rejects conflicting revisions.
    /// </summary>
    public async Task<ImportBatchResult> ImportAsync(ImportBatchRequest batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);

        ValidateIdentifier(batch.SourceSystem, "sourceSystem");

        if (batch.DatasetId is not null)
        {
            ValidateIdentifier(batch.DatasetId, "datasetId");
        }

        if (batch.Records is null || batch.Records.Count is < 1 or > 500)
        {
            throw new ImportValidationException("An import batch must contain between 1 and 500 records.");
        }

        var imported = 0;
        var skipped = 0;

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Look up previously imported revisions once per batch rather than issuing
        // a separate PostgreSQL query for every row in large CSV uploads.
        var sourceIds = batch.Records
            .Where(record => record is not null)
            .Select(record => record.SourceRecordId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var existingRecords = await context.SourceRecords.AsNoTracking()
            .Where(record => record.SourceSystem == batch.SourceSystem
                && sourceIds.Contains(record.SourceRecordId))
            .ToListAsync(cancellationToken);

        var revisions = existingRecords.ToDictionary(
            record => (record.RecordType, record.SourceRecordId, record.SourceRevision));

        var memberships = new HashSet<(string RecordType, string SourceRecordId, string SourceRevision)>();

        if (batch.DatasetId is not null)
        {
            var existingMemberships = await context.DatasetMemberships.AsNoTracking()
                .Where(item => item.SourceSystem == batch.SourceSystem && item.DatasetId == batch.DatasetId
                    && sourceIds.Contains(item.SourceRecordId))
                .ToListAsync(cancellationToken);

            memberships.UnionWith(existingMemberships.Select(item => (item.RecordType, item.SourceRecordId, item.SourceRevision)));
        }

        var references = new ObjectReferenceResolver(context);

        foreach (var record in batch.Records)
        {
            if (record is null)
            {
                throw new ImportValidationException("Import records cannot be null.");
            }

            ValidateIdentifier(record.RecordType, "recordType");
            ValidateIdentifier(record.SourceRecordId, "sourceRecordId");
            ValidateIdentifier(record.SourceRevision, "sourceRevision");

            if (record.Data.ValueKind != JsonValueKind.Object)
            {
                throw new ImportValidationException("Each imported data value must be a JSON object.");
            }

            ObjectReferenceResolver.Validate(record);
            var canonicalJson = record.ObjectReferences is { Count: > 0 }
                ? JsonSerializer.Serialize(new
                {
                    data = record.Data,
                    objectReferences = new SortedDictionary<string, string>(record.ObjectReferences, StringComparer.Ordinal)
                })
                : JsonSerializer.Serialize(record.Data);
            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));

            var key = (record.RecordType, record.SourceRecordId, record.SourceRevision);

            if (revisions.TryGetValue(key, out var previous))
            {
                if (!string.Equals(previous.PayloadHash, payloadHash, StringComparison.Ordinal))
                {
                    throw new ImportConflictException(
                        $"Source record '{record.SourceRecordId}' changed without a new revision.");
                }

                AddMembership(batch, previous, memberships);
                skipped++;
                continue;
            }

            var data = await references.ResolveAsync(record, cancellationToken);
            var targetId = AddRecord(record.RecordType, data);

            var source = new SourceRecord
            {
                SourceSystem = batch.SourceSystem,
                RecordType = record.RecordType,
                SourceRecordId = record.SourceRecordId,
                SourceRevision = record.SourceRevision,
                SourceEventAt = record.SourceEventAt,
                ReceivedAt = DateTimeOffset.UtcNow,
                TargetId = targetId,
                PayloadHash = payloadHash
            };

            context.SourceRecords.Add(source);
            revisions.Add(key, source);
            AddMembership(batch, source, memberships);
            imported++;
        }

        try
        {
            var objects = context.ChangeTracker.Entries<ProductionObject>()
                .Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity).ToList();
            var relations = context.ChangeTracker.Entries<ObjectRelation>()
                .Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity).ToList();

            // Acquire the graph lock before writing canonical records so startup reconciliation
            // and other projection writers see a consistent set of committed objects.
            if (objects.Count > 0 || relations.Count > 0)
            {
                await ProductionGraph.AcquireWriteLockAsync((NpgsqlTransaction)transaction.GetDbTransaction(), cancellationToken);
            }

            await context.SaveChangesAsync(cancellationToken);
            await ProductionGraph.ProjectAsync((NpgsqlTransaction)transaction.GetDbTransaction(), objects, relations, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // A single upload can contain thousands of batches; do not retain all imported entities.
            context.ChangeTracker.Clear();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ImportConflictException("A canonical record or source revision already exists.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres
            && postgres.SqlState is PostgresErrorCodes.ForeignKeyViolation
                or PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NotNullViolation)
        {
            throw new ImportValidationException("An imported record violates a database constraint or references a missing record.");
        }

        return new ImportBatchResult
        {
            SourceSystem = batch.SourceSystem,
            ImportedCount = imported,
            SkippedCount = skipped
        };
    }

    /// <summary>
    /// Records membership for both new and identical replayed revisions within the import transaction.
    /// </summary>
    private void AddMembership(ImportBatchRequest batch, SourceRecord source, HashSet<(string RecordType, string SourceRecordId, string SourceRevision)> memberships)
    {
        if (batch.DatasetId is null || !memberships.Add((source.RecordType, source.SourceRecordId, source.SourceRevision)))
        {
            return;
        }

        context.DatasetMemberships.Add(new DatasetMembership
        {
            SourceSystem = source.SourceSystem,
            DatasetId = batch.DatasetId,
            RecordType = source.RecordType,
            SourceRecordId = source.SourceRecordId,
            SourceRevision = source.SourceRevision
        });
    }

    private string AddRecord(string recordType, JsonElement data)
    {
        switch (recordType)
        {
            case nameof(PlanTask):
            {
                var task = Deserialize<PlanTask>(data);
                ValidateIdentifier(task.Id, "data.id");
                context.PlanTasks.Add(task);
                return task.Id;
            }
            case nameof(PlanTaskRevision):
            {
                var revision = Deserialize<PlanTaskRevision>(data);
                ValidateIdentifier(revision.Id, "data.id");
                ValidateIdentifier(revision.TaskId, "data.taskId");

                if (revision.RevisionNumber <= 0 || revision.PlannedQuantity < 0m
                    || (revision.EffectiveTo.HasValue && revision.EffectiveTo <= revision.EffectiveFrom))
                {
                    throw new ImportValidationException("Invalid production task revision number, quantity, or effective period.");
                }

                context.PlanTaskRevisions.Add(revision);
                return revision.Id;
            }
            case nameof(Execution):
            {
                var execution = Deserialize<Execution>(data);
                ValidateIdentifier(execution.Id, "data.id");
                ValidateIdentifier(execution.TaskRevisionId, "data.taskRevisionId");

                if (execution.EndAt < execution.StartAt)
                {
                    throw new ImportValidationException("An execution cannot end before it starts.");
                }

                context.Executions.Add(execution);
                return execution.Id;
            }
            case nameof(Equipment):
            {
                var equipment = Deserialize<Equipment>(data);
                ValidateIdentifier(equipment.Id, "data.id");
                context.Equipment.Add(equipment);
                return equipment.Id;
            }
            case nameof(Downtime):
            {
                var downtime = Deserialize<Downtime>(data);
                ValidateIdentifier(downtime.Id, "data.id");
                ValidateIdentifier(downtime.EquipmentId, "data.equipmentId");

                if (downtime.EndAt < downtime.StartAt)
                {
                    throw new ImportValidationException("Downtime cannot end before it starts.");
                }

                context.Downtimes.Add(downtime);
                return downtime.Id;
            }
            case nameof(MaterialDefinition):
            {
                var material = Deserialize<MaterialDefinition>(data);
                ValidateIdentifier(material.Id, "data.id");
                context.MaterialDefinitions.Add(material);
                return material.Id;
            }
            case nameof(MaterialDefinitionVersion):
            {
                var version = Deserialize<MaterialDefinitionVersion>(data);
                ValidateIdentifier(version.Id, "data.id");
                context.MaterialDefinitionVersions.Add(version);
                return version.Id;
            }
            case nameof(MaterialLot):
            {
                var lot = Deserialize<MaterialLot>(data);
                ValidateIdentifier(lot.Id, "data.id");
                context.MaterialLots.Add(lot);
                return lot.Id;
            }
            case nameof(MaterialMovement):
            {
                var movement = Deserialize<MaterialMovement>(data);
                ValidateIdentifier(movement.Id, "data.id");

                if (movement.Quantity <= 0m
                    || (movement.Kind == MaterialMovementKind.Output) != movement.OutputQuality.HasValue)
                {
                    throw new ImportValidationException("Material movements must have positive quantities and valid output quality.");
                }

                if (movement.Kind == MaterialMovementKind.Return && string.IsNullOrWhiteSpace(movement.ReversesMovementId))
                {
                    throw new ImportValidationException("A material return must identify the consumption event it reverses.");
                }

                context.MaterialMovements.Add(movement);
                return movement.Id;
            }
            case nameof(ConsumptionNorm):
            {
                var norm = Deserialize<ConsumptionNorm>(data);
                ValidateIdentifier(norm.Id, "data.id");

                if (norm.QuantityPerOutput <= 0m)
                {
                    throw new ImportValidationException("Consumption norms must have a positive material rate.");
                }

                context.ConsumptionNorms.Add(norm);
                return norm.Id;
            }
            case nameof(PlanTaskNorm):
            {
                var binding = Deserialize<PlanTaskNorm>(data);
                ValidateIdentifier(binding.TaskRevisionId, "data.taskRevisionId");
                ValidateIdentifier(binding.MaterialId, "data.materialId");
                context.PlanTaskNorms.Add(binding);
                return $"{binding.TaskRevisionId}/{binding.MaterialId}";
            }
            case nameof(ObjectType):
            {
                var type = Deserialize<ObjectType>(data);
                ValidateIdentifier(type.Id, "data.id");
                ValidateObjectName(type.Name);
                context.ObjectTypes.Add(type);
                return type.Id;
            }
            case nameof(RelationType):
            {
                var type = Deserialize<RelationType>(data);
                ValidateIdentifier(type.Id, "data.id");
                ValidateObjectName(type.Name);
                context.RelationTypes.Add(type);
                return type.Id;
            }
            case nameof(ProductionObject):
            {
                var item = Deserialize<ProductionObject>(data);
                ValidateIdentifier(item.Id, "data.id");
                ValidateIdentifier(item.TypeId, "data.typeId");
                ValidateObjectName(item.Name);

                if (item.EquipmentId is not null)
                    ValidateIdentifier(item.EquipmentId, "data.equipmentId");

                if (item.MaterialLotId is not null)
                    ValidateIdentifier(item.MaterialLotId, "data.materialLotId");

                if (item.EquipmentId is not null && item.MaterialLotId is not null)
                {
                    throw new ImportValidationException("A production object may reference only one canonical record.");
                }

                context.ProductionObjects.Add(item);
                return item.Id;
            }
            case nameof(ObjectRelation):
            {
                var relation = Deserialize<ObjectRelation>(data);
                ValidateIdentifier(relation.Id, "data.id");
                ValidateIdentifier(relation.RelationTypeId, "data.relationTypeId");
                ValidateIdentifier(relation.FromObjectId, "data.fromObjectId");
                ValidateIdentifier(relation.ToObjectId, "data.toObjectId");
                context.ObjectRelations.Add(relation);
                return relation.Id;
            }
            case nameof(ParameterDefinition):
            {
                var definition = Deserialize<ParameterDefinition>(data);
                ValidateIdentifier(definition.Id, "data.id");
                ValidateObjectName(definition.Name);

                if (!Enum.IsDefined(definition.ValueKind) || (definition.UnitId is not null
                    && (definition.ValueKind != ParameterValueKind.Number || string.IsNullOrWhiteSpace(definition.UnitId) || definition.UnitId.Length > 50)))
                {
                    throw new ImportValidationException("Invalid parameter value kind or unit.");
                }

                context.ParameterDefinitions.Add(definition);
                return definition.Id;
            }
            case nameof(ObjectParameter):
            {
                var parameter = Deserialize<ObjectParameter>(data);
                ValidateIdentifier(parameter.Id, "data.id");
                ValidateIdentifier(parameter.ObjectId, "data.objectId");
                ValidateIdentifier(parameter.ParameterId, "data.parameterId");

                if (parameter.RelationId is not null)
                    ValidateIdentifier(parameter.RelationId, "data.relationId");

                ValidateParameterValue(parameter);
                context.ObjectParameters.Add(parameter);
                return parameter.Id;
            }
            case nameof(ObjectAlias):
            {
                var alias = Deserialize<ObjectAlias>(data);
                ValidateIdentifier(alias.Id, "data.id");
                ValidateIdentifier(alias.SourceSystem, "data.sourceSystem");
                ValidateIdentifier(alias.ExternalId, "data.externalId");
                ValidateIdentifier(alias.ObjectId, "data.objectId");
                context.ObjectAliases.Add(alias);
                return alias.Id;
            }
            default:
                throw new ImportValidationException($"Unsupported record type '{recordType}'.");
        }
    }

    /// <summary>
    /// Validates names used by the generic object catalog.
    /// </summary>
    private static void ValidateObjectName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
        {
            throw new ImportValidationException("'data.name' must contain between 1 and 200 characters.");
        }
    }

    /// <summary>
    /// Enforces a single value matching the observation kind before saving it.
    /// The database additionally checks the referenced parameter definition.
    /// </summary>
    private static void ValidateParameterValue(ObjectParameter parameter)
    {
        var count = (parameter.NumberValue.HasValue ? 1 : 0)
            + (parameter.TextValue is not null ? 1 : 0)
            + (parameter.BooleanValue.HasValue ? 1 : 0)
            + (parameter.DateTimeValue.HasValue ? 1 : 0);

        var matchesKind = parameter.ValueKind switch
        {
            ParameterValueKind.Number => parameter.NumberValue.HasValue,
            ParameterValueKind.Text => parameter.TextValue is not null && parameter.TextValue.Length <= 2000,
            ParameterValueKind.Boolean => parameter.BooleanValue.HasValue,
            ParameterValueKind.DateTime => parameter.DateTimeValue.HasValue,
            _ => false
        };

        if (count != 1 || !matchesKind)
        {
            throw new ImportValidationException("An object parameter requires exactly one value matching its value kind.");
        }
    }

    private T Deserialize<T>(JsonElement data) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(data, _serializerOptions)
                ?? throw new ImportValidationException("The imported data cannot be null.");
        }
        catch (JsonException exception)
        {
            throw new ImportValidationException($"Invalid {typeof(T).Name} record: {exception.Message}");
        }
    }

    private void ValidateIdentifier(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100)
        {
            throw new ImportValidationException($"'{name}' must contain between 1 and 100 characters.");
        }
    }
}
