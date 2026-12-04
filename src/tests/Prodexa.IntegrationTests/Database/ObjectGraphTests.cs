using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Prodexa.Core.Objects;
using Prodexa.Importing.Models;
using Prodexa.Importing.Services;
using Prodexa.Objects.Models;
using Prodexa.Persistence;
using Xunit;

namespace Prodexa.IntegrationTests.Database;

/// <summary>
/// Verifies graph traversal, canonical projection and atomic import against Apache AGE.
/// </summary>
[Collection("PostgreSQL")]
public sealed class ObjectGraphTests(PostgreSqlFixture database)
{
    /// <summary>
    /// Cycles and multiple paths are traversed without duplicate nodes or edges.
    /// Identifiers containing quotes and dollar signs remain ordinary bound values.
    /// </summary>
    [Fact]
    public async Task Graph_TraversesCyclesAndHonorsEdgeBudget()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var typeId = $"type-{suffix}";
        var relationTypeId = $"link-{suffix}";
        var first = $"A-'$-{suffix}";
        var second = $"B-{suffix}";
        var third = $"C-{suffix}";
        var fourth = $"D-{suffix}";
        var batch = new ImportBatchRequest
        {
            SourceSystem = $"graph-{suffix}",
            Records = new List<ImportRecordRequest>
            {
                Record("ObjectType", typeId, new { id = typeId, name = "Item" }),
                Record("RelationType", relationTypeId, new { id = relationTypeId, name = "Linked to" }),
                Record("ProductionObject", first, new { id = first, typeId, name = "First" }),
                Record("ProductionObject", second, new { id = second, typeId, name = "Second" }),
                Record("ProductionObject", third, new { id = third, typeId, name = "Third" }),
                Record("ProductionObject", fourth, new { id = fourth, typeId, name = "Fourth" }),
                Relation($"R1-{suffix}", relationTypeId, first, second),
                Relation($"R2-{suffix}", relationTypeId, second, third),
                Relation($"R3-{suffix}", relationTypeId, third, first),
                Relation($"R4-{suffix}", relationTypeId, second, fourth),
                Relation($"R5-{suffix}", relationTypeId, first, third)
            }
        };

        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/import/records", batch);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var root = Uri.EscapeDataString(first);
        var graph = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{root}/graph?depth=5&direction=both");
        Assert.NotNull(graph);
        Assert.False(graph.Truncated);
        Assert.Equal(first, graph.RootId);
        Assert.Equal(4, graph.Objects.Count);
        Assert.Equal(5, graph.Relations.Count);
        Assert.Equal(4, graph.Objects.Select(item => item.Id).Distinct().Count());
        Assert.Equal(5, graph.Relations.Select(item => item.Id).Distinct().Count());

        var rootOnly = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{root}/graph?depth=0");
        Assert.NotNull(rootOnly);
        Assert.Equal(first, Assert.Single(rootOnly.Objects).Id);
        Assert.Empty(rootOnly.Relations);

        var limited = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{root}/graph?depth=5&limit=2");
        Assert.NotNull(limited);
        Assert.True(limited.Truncated);
        Assert.Equal(2, limited.Relations.Count);

        var exact = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{root}/graph?depth=5&limit=5");
        Assert.NotNull(exact);
        Assert.False(exact.Truncated);
        Assert.Equal(5, exact.Relations.Count);
    }

    /// <summary>
    /// If an existing relational endpoint is absent from AGE, the entire import rolls back.
    /// Startup reconciliation restores existing objects, after which the same batch succeeds.
    /// </summary>
    [Fact]
    public async Task Projection_RollsBackAndReconcilesExistingRelationalObjects()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var typeId = $"type-{suffix}";
        var relationTypeId = $"link-{suffix}";
        var existingId = $"old-{suffix}";
        var newId = $"new-{suffix}";
        var relationId = $"relation-{suffix}";
        var sourceSystem = $"source-{suffix}";

        await using (var context = database.CreateContext())
        {
            context.ObjectTypes.Add(new ObjectType { Id = typeId, Name = "Item" });
            context.RelationTypes.Add(new RelationType { Id = relationTypeId, Name = "Link" });
            context.ProductionObjects.Add(new ProductionObject { Id = existingId, TypeId = typeId, Name = "Existing object" });
            await context.SaveChangesAsync();
        }

        var batch = new ImportBatchRequest
        {
            SourceSystem = sourceSystem,
            Records = new List<ImportRecordRequest>
            {
                Record("ProductionObject", newId, new { id = newId, typeId, name = "New object" }),
                Relation(relationId, relationTypeId, newId, existingId)
            }
        };

        await using (var context = database.CreateContext())
        {
            var importer = new ManufacturingImportService(context);
            await Assert.ThrowsAsync<InvalidOperationException>(() => importer.ImportAsync(batch, CancellationToken.None));
        }

        await using (var context = database.CreateContext())
        {
            Assert.False(await context.ProductionObjects.AnyAsync(item => item.Id == newId));
            Assert.False(await context.ObjectRelations.AnyAsync(item => item.Id == relationId));
            Assert.False(await context.SourceRecords.AnyAsync(item => item.SourceSystem == sourceSystem));

            await using var transaction = await context.Database.BeginTransactionAsync();
            var dbTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();
            await AgeDatabase.PrepareSessionAsync(dbTransaction);
            Assert.False(await ProductionGraphReader.ContainsObjectAsync(dbTransaction, newId, CancellationToken.None));
            await transaction.CommitAsync();
        }

        await using (var context = database.CreateContext())
        {
            await AgeDatabase.InitializeAsync(context);
            await AgeDatabase.InitializeAsync(context);

            var importer = new ManufacturingImportService(context);
            var result = await importer.ImportAsync(batch, CancellationToken.None);
            Assert.Equal(2, result.ImportedCount);

            await AgeDatabase.InitializeAsync(context);
        }

        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var graph = await client.GetFromJsonAsync<ObjectGraph>($"/api/objects/{newId}/graph?direction=outgoing");
        Assert.NotNull(graph);
        Assert.Equal(2, graph.Objects.Count);
        Assert.Equal(relationId, Assert.Single(graph.Relations).Id);
    }

    /// <summary>
    /// Invalid traversal bounds and directions are rejected before querying AGE.
    /// </summary>
    [Theory]
    [InlineData("depth=-1")]
    [InlineData("depth=6")]
    [InlineData("limit=0")]
    [InlineData("limit=501")]
    [InlineData("direction=sideways")]
    public async Task Graph_RejectsInvalidArguments(string query)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/objects/unknown/graph?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Creates a source revision with explicit provenance.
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
    /// Creates a canonical directed relationship import record.
    /// </summary>
    private static ImportRecordRequest Relation(string id, string relationTypeId, string fromObjectId, string toObjectId)
    {
        return Record("ObjectRelation", id, new { id, relationTypeId, fromObjectId, toObjectId });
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
