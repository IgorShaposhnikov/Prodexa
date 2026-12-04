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
/// Verifies industry-independent object imports, typed observations and relational integrity.
/// </summary>
[Collection("PostgreSQL")]
public sealed class ObjectImportTests(PostgreSqlFixture database)
{
    /// <summary>
    /// A data-defined object type, directed relationship and two observations can be imported
    /// in a single batch. Observations retain their history and provenance.
    /// </summary>
    [Fact]
    public async Task ImportRecords_StoresObjectRelationsAndParameterHistory()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var typeId = $"billet-{suffix}";
        var relationTypeId = $"processed-{suffix}";
        var objectId = $"B-{suffix}";
        var equipmentId = $"E-{suffix}";
        var equipmentObjectId = $"O-{suffix}";
        var relationId = $"R-{suffix}";
        var parameterId = $"temperature-{suffix}";
        var observedAt = new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

        var batch = new ImportBatchRequest
        {
            SourceSystem = $"test-{suffix}",
            Records = new List<ImportRecordRequest>
            {
                Record("ObjectType", typeId, new { id = typeId, name = "Billet" }),
                Record("Equipment", equipmentId, new { id = equipmentId }),
                Record("ObjectType", $"machine-{suffix}", new { id = $"machine-{suffix}", name = "Machine" }),
                Record("ProductionObject", objectId, new { id = objectId, typeId, name = "Billet" }),
                Record("ProductionObject", equipmentObjectId, new { id = equipmentObjectId, typeId = $"machine-{suffix}", name = "Casting machine", equipmentId }),
                Record("RelationType", relationTypeId, new { id = relationTypeId, name = "Processed on" }),
                Record("ObjectRelation", relationId, new { id = relationId, relationTypeId, fromObjectId = objectId, toObjectId = equipmentObjectId }),
                Record("ParameterDefinition", parameterId, new { id = parameterId, name = "Temperature", valueKind = "Number", unitId = "degC" }),
                Record("ObjectParameter", $"P1-{suffix}", new { id = $"P1-{suffix}", objectId, parameterId, relationId, valueKind = "Number", observedAt, numberValue = 1200.25m }),
                Record("ObjectParameter", $"P2-{suffix}", new { id = $"P2-{suffix}", objectId, parameterId, relationId, valueKind = "Number", observedAt = observedAt.AddMinutes(5), numberValue = 1150.5m })
            }
        };

        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportBatchResult>();
        Assert.NotNull(result);
        Assert.Equal(batch.Records.Count, result.ImportedCount);

        var replayResponse = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);

        var replay = await replayResponse.Content.ReadFromJsonAsync<ImportBatchResult>();
        Assert.NotNull(replay);
        Assert.Equal(0, replay.ImportedCount);
        Assert.Equal(batch.Records.Count, replay.SkippedCount);

        var objects = await client.GetFromJsonAsync<List<ProductionObject>>($"/api/objects?typeId={typeId}&search={objectId}&limit=1");
        Assert.NotNull(objects);
        Assert.Equal(objectId, Assert.Single(objects).Id);

        var detail = await client.GetFromJsonAsync<ProductionObject>($"/api/objects/{equipmentObjectId}");
        Assert.NotNull(detail);
        Assert.Equal(equipmentId, detail.EquipmentId);

        var relations = await client.GetFromJsonAsync<List<ObjectRelation>>($"/api/objects/{objectId}/relations");
        Assert.NotNull(relations);
        Assert.Equal(relationId, Assert.Single(relations).Id);

        var incoming = await client.GetFromJsonAsync<List<ObjectRelation>>($"/api/objects/{equipmentObjectId}/relations");
        Assert.NotNull(incoming);
        Assert.Equal(relationId, Assert.Single(incoming).Id);

        var history = await client.GetFromJsonAsync<List<ObjectParameter>>($"/api/objects/{objectId}/parameters?parameterId={parameterId}");
        Assert.NotNull(history);
        Assert.Equal(2, history.Count);
        Assert.Equal(1150.5m, history[0].NumberValue);
        Assert.Equal(1200.25m, history[1].NumberValue);

        var page = await client.GetFromJsonAsync<List<ObjectParameter>>($"/api/objects/{objectId}/parameters?offset=1&limit=1");
        Assert.NotNull(page);
        Assert.Equal(1200.25m, Assert.Single(page).NumberValue);

        await using var context = database.CreateContext();
        var relation = await context.ObjectRelations.SingleAsync(item => item.Id == relationId);
        Assert.Equal(objectId, relation.FromObjectId);
        Assert.Equal(equipmentObjectId, relation.ToObjectId);
        Assert.Equal(equipmentId, (await context.ProductionObjects.SingleAsync(item => item.Id == equipmentObjectId)).EquipmentId);

        var observations = await context.ObjectParameters.Where(item => item.ObjectId == objectId)
            .OrderBy(item => item.ObservedAt).ToListAsync();
        Assert.Equal(2, observations.Count);
        Assert.Equal(1200.25m, observations[0].NumberValue);
        Assert.Equal(1150.5m, observations[1].NumberValue);
        Assert.All(observations, item => Assert.Equal(relationId, item.RelationId));
        Assert.Equal(batch.Records.Count, await context.SourceRecords.CountAsync(item => item.SourceSystem == batch.SourceSystem));
    }

    /// <summary>
    /// Different source column names can populate a new object type using the existing CSV mapping API.
    /// </summary>
    [Fact]
    public async Task CsvMapping_ImportsDataDefinedObjectType()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var typeId = $"coil-{suffix}";
        var profileId = $"profile-{suffix}";
        var sourceSystem = $"csv-{suffix}";
        var objectId = $"C-{suffix}";

        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var registration = await client.PostAsJsonAsync("/api/import/records", new ImportBatchRequest
        {
            SourceSystem = sourceSystem,
            Records = new List<ImportRecordRequest>
            {
                Record("ObjectType", typeId, new { id = typeId, name = "Coil" })
            }
        });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);

        var mapping = new
        {
            id = profileId,
            name = "Coil source",
            sourceSystem,
            target = "ProductionObject",
            sourceRecordIdColumn = "coil_no",
            fields = new
            {
                id = new { column = "coil_no" },
                typeId = new { constant = typeId },
                name = new { column = "description" }
            }
        };

        var created = await client.PostAsJsonAsync("/api/import/mappings", mapping);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var file = new MultipartFormDataContent();
        file.Add(new ByteArrayContent(Encoding.UTF8.GetBytes($"coil_no,description\n{objectId},Steel coil\n")), "file", "coils.csv");

        var imported = await client.PostAsync($"/api/import/mappings/{profileId}/import?datasetId=coils", file);
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);

        var result = await imported.Content.ReadFromJsonAsync<CsvMappingImportResult>();
        Assert.NotNull(result);
        Assert.Equal(1, result.ImportedCount);

        await using var context = database.CreateContext();
        var item = await context.ProductionObjects.SingleAsync(item => item.Id == objectId);
        Assert.Equal(typeId, item.TypeId);
        Assert.Equal("Steel coil", item.Name);

        var graph = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{objectId}/graph");
        Assert.NotNull(graph);
        Assert.Equal(objectId, Assert.Single(graph.Objects).Id);
        Assert.Empty(graph.Relations);
        Assert.False(graph.Truncated);
    }

    /// <summary>
    /// A mismatched definition kind or an observation with multiple values is rejected atomically.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportRecords_RejectsInvalidParameterValues(bool multipleValues)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var typeId = $"type-{suffix}";
        var objectId = $"object-{suffix}";
        var parameterId = $"parameter-{suffix}";
        var batch = new ImportBatchRequest
        {
            SourceSystem = $"test-{suffix}",
            Records = new List<ImportRecordRequest>
            {
                Record("ObjectType", typeId, new { id = typeId, name = "Item" }),
                Record("ProductionObject", objectId, new { id = objectId, typeId, name = "Item" }),
                Record("ParameterDefinition", parameterId, new { id = parameterId, name = "Mass", valueKind = "Number", unitId = "kg" }),
                Record("ObjectParameter", $"P-{suffix}", new
                {
                    id = $"P-{suffix}", objectId, parameterId,
                    valueKind = multipleValues ? "Number" : "Text",
                    observedAt = DateTimeOffset.UtcNow,
                    numberValue = multipleValues ? 12m : (decimal?)null,
                    textValue = "invalid"
                })
            }
        };

        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = database.CreateContext();
        Assert.False(await context.ProductionObjects.AnyAsync(item => item.Id == objectId));
        Assert.False(await context.SourceRecords.AnyAsync(item => item.SourceSystem == batch.SourceSystem));
    }

    /// <summary>
    /// Unknown objects are not confused with empty histories.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("/parameters")]
    [InlineData("/relations")]
    [InlineData("/graph")]
    public async Task ObjectQueries_ReturnNotFoundForUnknownObject(string path)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/objects/missing-{Guid.NewGuid():N}{path}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// Object listing rejects invalid paging boundaries.
    /// </summary>
    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 0)]
    [InlineData(0, 501)]
    public async Task ObjectQueries_RejectInvalidPaging(int offset, int limit)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/objects?offset={offset}&limit={limit}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// The committed traceability sample imports and can be replayed without duplicating observations.
    /// </summary>
    [Fact]
    public async Task TraceabilitySample_ImportsAndExposesExpectedHistory()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var json = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "traceability-demo.json"));

        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/import/records", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportBatchResult>();
        Assert.NotNull(result);
        Assert.Equal(21, result.ImportedCount + result.SkippedCount);

        using var replayContent = new StringContent(json, Encoding.UTF8, "application/json");
        var replayResponse = await client.PostAsync("/api/import/records", replayContent);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);

        var replay = await replayResponse.Content.ReadFromJsonAsync<ImportBatchResult>();
        Assert.NotNull(replay);
        Assert.Equal(0, replay.ImportedCount);
        Assert.Equal(21, replay.SkippedCount);

        var history = await client.GetFromJsonAsync<List<ObjectParameter>>("/api/objects/TRACE-BILLET-01/parameters");
        Assert.NotNull(history);
        Assert.Equal(2, history.Count);
        Assert.Equal(1150.5m, history[0].NumberValue);
        Assert.Equal(1200.25m, history[1].NumberValue);

        var relations = await client.GetFromJsonAsync<List<ObjectRelation>>("/api/objects/TRACE-SHEET-01/relations");
        Assert.NotNull(relations);
        Assert.Equal("TRACE-BILLET-01", Assert.Single(relations).ToObjectId);

        var graph = await client.GetFromJsonAsync<ObjectGraph>("/api/objects/TRACE-SHEET-01/graph?depth=2&direction=outgoing");
        Assert.NotNull(graph);
        Assert.False(graph.Truncated);
        Assert.Equal("TRACE-SHEET-01", graph.RootId);
        Assert.Equal(4, graph.Objects.Count);
        Assert.Equal(3, graph.Relations.Count);
        Assert.Contains(graph.Objects, item => item.Id == "TRACE-HEAT-01");
        Assert.Contains(graph.Objects, item => item.Id == "TRACE-CASTER-01");

        var direct = await client.GetFromJsonAsync<ObjectGraph>("/api/objects/TRACE-SHEET-01/graph?depth=1&direction=outgoing");
        Assert.NotNull(direct);
        Assert.Equal(2, direct.Objects.Count);
        Assert.Single(direct.Relations);

        var reverse = await client.GetFromJsonAsync<ObjectGraph>("/api/objects/TRACE-HEAT-01/graph?depth=2&direction=incoming");
        Assert.NotNull(reverse);
        Assert.Equal(3, reverse.Objects.Count);
        Assert.Equal(2, reverse.Relations.Count);
        Assert.DoesNotContain(reverse.Objects, item => item.Id == "TRACE-CASTER-01");

        var bounded = await client.GetFromJsonAsync<ObjectGraph>("/api/objects/TRACE-SHEET-01/graph?depth=2&direction=outgoing&limit=1");
        Assert.NotNull(bounded);
        Assert.True(bounded.Truncated);
        Assert.Equal(2, bounded.Objects.Count);
        Assert.Single(bounded.Relations);
    }

    /// <summary>
    /// Builds an import record with its external source identity.
    /// </summary>
    private static ImportRecordRequest Record(string type, string id, object data)
    {
        return new ImportRecordRequest
        {
            RecordType = type,
            SourceRecordId = id,
            SourceRevision = "1",
            Data = JsonSerializer.SerializeToElement(data)
        };
    }

    /// <summary>
    /// Hosts the actual API against the dedicated integration database.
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
}
