using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Prodexa.Core.Objects;
using Prodexa.Importing.Models;
using Prodexa.Objects.Models;
using Xunit;

namespace Prodexa.IntegrationTests.Database;

/// <summary>
/// Verifies cross-source identity resolution through JSON, CSV and the public graph API.
/// </summary>
[Collection("PostgreSQL")]
public sealed class ObjectAliasTests(PostgreSqlFixture database)
{
    /// <summary>
    /// Two source namespaces can identify the same canonical object using different IDs,
    /// while identical external IDs in different namespaces can identify different objects.
    /// </summary>
    [Fact]
    public async Task Import_CombinesExternalReferencesWithoutDuplicatingObjects()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);
        var relationId = $"link-{sample.Suffix}";
        var observationId = $"observation-{sample.Suffix}";
        var relation = Record("ObjectRelation", relationId, new
        {
            id = relationId, relationTypeId = sample.RelationTypeId, fromObjectId = "MES-01", toObjectId = "MES-01"
        }, new Dictionary<string, string> { ["fromObjectId"] = sample.Mes, ["toObjectId"] = sample.Erp });

        var observation = Record("ObjectParameter", observationId, new
        {
            id = observationId, objectId = "ERP-99", parameterId = sample.ParameterId,
            valueKind = "Number", observedAt = DateTimeOffset.UtcNow, numberValue = 12.5m
        }, new Dictionary<string, string> { ["objectId"] = sample.Erp });

        var batch = Batch(sample.Erp, relation, observation);
        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var replay = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayResult = await replay.Content.ReadFromJsonAsync<ImportBatchResult>();
        Assert.NotNull(replayResult);
        Assert.Equal(0, replayResult.ImportedCount);
        Assert.Equal(2, replayResult.SkippedCount);

        var resolved = await client.GetFromJsonAsync<ProductionObject>($"/api/object-aliases/resolve?sourceSystem={sample.Erp}&externalId=ERP-99");
        Assert.NotNull(resolved);
        Assert.Equal(sample.FirstId, resolved.Id);

        var aliases = await client.GetFromJsonAsync<List<ObjectAlias>>($"/api/objects/{sample.FirstId}/aliases");
        Assert.NotNull(aliases);
        Assert.Equal(2, aliases.Count);

        var graph = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{sample.FirstId}/graph?direction=outgoing");
        Assert.NotNull(graph);
        Assert.Equal(2, graph.Objects.Count);
        Assert.Equal(sample.SecondId, Assert.Single(graph.Relations).ToObjectId);

        var history = await client.GetFromJsonAsync<List<ObjectParameter>>($"/api/objects/{sample.FirstId}/parameters");
        Assert.NotNull(history);
        Assert.Equal(12.5m, Assert.Single(history).NumberValue);

        var changedBinding = Record("ObjectRelation", relationId, relation.Data,
            new Dictionary<string, string> { ["fromObjectId"] = sample.Erp, ["toObjectId"] = sample.Mes });
        var conflict = await client.PostAsJsonAsync("/api/import/records", Batch(sample.Erp, changedBinding));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        await using var context = database.CreateContext();
        Assert.Equal(2, await context.ProductionObjects.CountAsync(item => item.TypeId == sample.TypeId));
        Assert.Equal(2, await context.SourceRecords.CountAsync(item => item.SourceSystem == sample.Erp));
    }

    /// <summary>
    /// A stored CSV rule retains the reference namespace and resolves observations at import time.
    /// </summary>
    [Fact]
    public async Task CsvMapping_ResolvesRegisteredExternalIdentifier()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);
        var profileId = $"profile-{sample.Suffix}";
        var mapping = new
        {
            id = profileId,
            name = "Measurement source",
            sourceSystem = sample.Erp,
            target = "ObjectParameter",
            fields = new Dictionary<string, object>
            {
                ["id"] = new { generate = "stable_id" },
                ["objectId"] = new { column = "external_no", referenceSourceSystem = sample.Erp },
                ["parameterId"] = new { constant = sample.ParameterId },
                ["valueKind"] = new { constant = "Number" },
                ["observedAt"] = new { column = "timestamp", convertTo = "datetime_utc" },
                ["numberValue"] = new { column = "reading", convertTo = "decimal" }
            }
        };

        var created = await client.PostAsJsonAsync("/api/import/mappings", mapping);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var saved = await client.GetFromJsonAsync<CsvMappingDefinition>($"/api/import/mappings/{profileId}");
        Assert.NotNull(saved);
        Assert.Equal(sample.Erp, saved.Fields["objectId"].ReferenceSourceSystem);

        using var file = new MultipartFormDataContent();
        file.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("external_no,timestamp,reading\nERP-99,2026-11-01T10:00:00Z,42.25\n")), "file", "measurements.csv");

        var imported = await client.PostAsync($"/api/import/mappings/{profileId}/import?datasetId=measurements", file);
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);

        var result = await imported.Content.ReadFromJsonAsync<CsvMappingImportResult>();
        Assert.NotNull(result);
        Assert.Equal(1, result.ImportedCount);

        var history = await client.GetFromJsonAsync<List<ObjectParameter>>($"/api/objects/{sample.FirstId}/parameters");
        Assert.NotNull(history);
        Assert.Equal(42.25m, Assert.Single(history).NumberValue);
    }

    /// <summary>
    /// A missing external identity rejects the whole batch without leaving newly imported objects.
    /// </summary>
    [Fact]
    public async Task Import_RejectsMissingReferenceAtomically()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);
        var objectId = $"new-{sample.Suffix}";
        var source = $"missing-{sample.Suffix}";
        var relationId = $"missing-link-{sample.Suffix}";
        var batch = Batch(source,
            Record("ProductionObject", objectId, new { id = objectId, typeId = sample.TypeId, name = "New item" }),
            Record("ObjectRelation", relationId, new
            {
                id = relationId, relationTypeId = sample.RelationTypeId, fromObjectId = objectId, toObjectId = "UNKNOWN"
            }, new Dictionary<string, string> { ["toObjectId"] = sample.Erp }));

        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = database.CreateContext();
        Assert.False(await context.ProductionObjects.AnyAsync(item => item.Id == objectId));
        Assert.False(await context.SourceRecords.AnyAsync(item => item.SourceSystem == source));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/object-aliases/resolve?sourceSystem={sample.Erp}&externalId=UNKNOWN")).StatusCode);
    }

    /// <summary>
    /// An external identity cannot be reassigned to another canonical object.
    /// </summary>
    [Fact]
    public async Task Import_RejectsConflictingAlias()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);

        var response = await client.PostAsJsonAsync("/api/import/records", Batch(sample.Erp,
            Alias($"conflict-{sample.Suffix}", sample.Mes, "MES-01", sample.SecondId)));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var resolved = await client.GetFromJsonAsync<ProductionObject>($"/api/object-aliases/resolve?sourceSystem={sample.Mes}&externalId=MES-01");
        Assert.NotNull(resolved);
        Assert.Equal(sample.FirstId, resolved.Id);
    }

    /// <summary>
    /// A binding cannot override a non-reference field or exploit case-insensitive JSON deserialization.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_RejectsInvalidReferenceBinding(bool duplicateProperty)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);
        var id = $"invalid-{sample.Suffix}";

        var data = new Dictionary<string, object>
        {
            ["id"] = id, ["objectId"] = "ERP-99", ["parameterId"] = sample.ParameterId,
            ["valueKind"] = "Number", ["observedAt"] = DateTimeOffset.UtcNow, ["numberValue"] = 1m
        };

        if (duplicateProperty)
        {
            data["ObjectId"] = sample.SecondId;
        }

        var field = duplicateProperty ? "objectId" : "parameterId";
        var response = await client.PostAsJsonAsync("/api/import/records", Batch(sample.Erp,
            Record("ObjectParameter", id, data, new Dictionary<string, string> { [field] = sample.Erp })));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// The committed example joins MES links with ERP CSV observations and safely replays both sources.
    /// </summary>
    [Fact]
    public async Task CrossSourceSample_CombinesGraphAndMeasurementHistory()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        foreach (var name in new[] { "cross-source-catalog.json", "cross-source-links.json" })
        {
            var json = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, name));
            var batch = JsonSerializer.Deserialize<ImportBatchRequest>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(batch);

            var imported = await client.PostAsJsonAsync("/api/import/records", batch);
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);

            var replay = await client.PostAsJsonAsync("/api/import/records", batch);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            var result = await replay.Content.ReadFromJsonAsync<ImportBatchResult>();
            Assert.NotNull(result);
            Assert.Equal(0, result.ImportedCount);
            Assert.Equal(batch.Records.Count, result.SkippedCount);
        }

        var mappingJson = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "cross-source-temperature-mapping.json"));
        using var mapping = new StringContent(mappingJson, Encoding.UTF8, "application/json");
        var created = await client.PostAsync("/api/import/mappings", mapping);
        Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);

        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "cross-source-temperature.csv"));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var file = new MultipartFormDataContent();
            file.Add(new ByteArrayContent(bytes), "file", "cross-source-temperature.csv");

            var imported = await client.PostAsync("/api/import/mappings/cross-erp-temperature-v1/import?datasetId=cross-temperature", file);
            Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
            var result = await imported.Content.ReadFromJsonAsync<CsvMappingImportResult>();
            Assert.NotNull(result);
            Assert.Equal(2, result.ImportedCount + result.SkippedCount);

            if (attempt == 1)
            {
                Assert.Equal(0, result.ImportedCount);
                Assert.Equal(2, result.SkippedCount);
            }
        }

        var mes = await client.GetFromJsonAsync<ProductionObject>("/api/object-aliases/resolve?sourceSystem=CROSS-MES&externalId=B-007");
        var erp = await client.GetFromJsonAsync<ProductionObject>("/api/object-aliases/resolve?sourceSystem=CROSS-ERP&externalId=LOT-9001");
        Assert.NotNull(mes);
        Assert.NotNull(erp);
        Assert.Equal("CROSS-BILLET-01", mes.Id);
        Assert.Equal(mes.Id, erp.Id);

        var graph = await client.GetFromJsonAsync<ObjectGraph>("/api/objects/CROSS-BILLET-01/graph");
        Assert.NotNull(graph);
        Assert.Equal(2, graph.Objects.Count);
        Assert.Equal("CROSS-MACHINE-01", Assert.Single(graph.Relations).ToObjectId);

        var history = await client.GetFromJsonAsync<List<ObjectParameter>>("/api/objects/CROSS-BILLET-01/parameters");
        Assert.NotNull(history);
        Assert.Equal(2, history.Count);
        Assert.Equal(1150.5m, history[0].NumberValue);
        Assert.Equal(1200.25m, history[1].NumberValue);
    }

    /// <summary>
    /// The overview aggregates real PostgreSQL records by source and type without client-side row loading.
    /// </summary>
    [Fact]
    public async Task StorageOverview_ReturnsSourceCountsAndRecordTypes()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var sample = await SeedAsync(client);

        var summary = await client.GetFromJsonAsync<StorageOverview>("/api/storage-overview");
        Assert.NotNull(summary);
        var source = Assert.Single(summary.Sources, item => item.SourceSystem == sample.Mes);

        Assert.Equal(8, source.Count);
        Assert.Equal(2, Assert.Single(source.RecordTypes, item => item.RecordType == "ProductionObject").Count);
        Assert.Equal(3, Assert.Single(source.RecordTypes, item => item.RecordType == "ObjectAlias").Count);
        Assert.Equal(source.Count, source.RecordTypes.Sum(item => item.Count));
        Assert.Equal(summary.SourceRecords, summary.Sources.Sum(item => item.Count));
        Assert.True(source.LatestReceivedAt > DateTimeOffset.MinValue);
    }

    /// <summary>
    /// Registers two canonical objects and independent MES and ERP identities.
    /// </summary>
    private static async Task<Sample> SeedAsync(HttpClient client)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var sample = new Sample(suffix, $"type-{suffix}", $"relation-{suffix}", $"parameter-{suffix}",
            $"A-{suffix}", $"B-{suffix}", $"MES-{suffix}", $"ERP-{suffix}");

        var batch = Batch(sample.Mes,
            Record("ObjectType", sample.TypeId, new { id = sample.TypeId, name = "Machine" }),
            Record("RelationType", sample.RelationTypeId, new { id = sample.RelationTypeId, name = "Linked to" }),
            Record("ParameterDefinition", sample.ParameterId, new { id = sample.ParameterId, name = "Mass", valueKind = "Number", unitId = "kg" }),
            Record("ProductionObject", sample.FirstId, new { id = sample.FirstId, typeId = sample.TypeId, name = "First" }),
            Record("ProductionObject", sample.SecondId, new { id = sample.SecondId, typeId = sample.TypeId, name = "Second" }),
            Alias($"alias-mes-{suffix}", sample.Mes, "MES-01", sample.FirstId),
            Alias($"alias-erp-{suffix}", sample.Erp, "ERP-99", sample.FirstId),
            Alias($"alias-erp2-{suffix}", sample.Erp, "MES-01", sample.SecondId));

        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return sample;
    }

    /// <summary>
    /// Builds a source revision including optional explicit object reference namespaces.
    /// </summary>
    private static ImportRecordRequest Record(string type, string id, object data, Dictionary<string, string>? references = null)
    {
        return new ImportRecordRequest
        {
            RecordType = type,
            SourceRecordId = id,
            SourceRevision = "1",
            Data = JsonSerializer.SerializeToElement(data),
            ObjectReferences = references
        };
    }

    /// <summary>
    /// Builds an external identity registration.
    /// </summary>
    private static ImportRecordRequest Alias(string id, string sourceSystem, string externalId, string objectId)
    {
        return Record("ObjectAlias", id, new { id, sourceSystem, externalId, objectId });
    }

    /// <summary>
    /// Builds an atomic source batch.
    /// </summary>
    private static ImportBatchRequest Batch(string sourceSystem, params ImportRecordRequest[] records)
    {
        return new ImportBatchRequest { SourceSystem = sourceSystem, Records = records.ToList() };
    }

    /// <summary>
    /// Hosts the application against the integration database.
    /// </summary>
    private static WebApplicationFactory<Program> CreateFactory()
    {
        var connectionString = Environment.GetEnvironmentVariable("PRODEXA_TEST_CONNECTION_STRING");

        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Development");
            host.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Prodexa"] = connectionString
                });
            });
        });
    }

    /// <summary>
    /// Unique source and object identifiers for one isolated test scenario.
    /// </summary>
    private sealed record Sample(string Suffix, string TypeId, string RelationTypeId, string ParameterId, string FirstId, string SecondId, string Mes, string Erp);
}
