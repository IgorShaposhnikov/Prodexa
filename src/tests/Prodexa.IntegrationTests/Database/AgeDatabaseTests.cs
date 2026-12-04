using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using Prodexa.Persistence;
using Xunit;
using EquipmentResource = Prodexa.Core.Resources.Equipment;

namespace Prodexa.IntegrationTests.Database;

/// <summary>
/// Verifies the AGE extension against real PostgreSQL, including parameterized traversal
/// and rollback of graph writes.
/// </summary>
[Collection("PostgreSQL")]
public sealed class AgeDatabaseTests(PostgreSqlFixture database)
{
    /// <summary>
    /// Initialization can be replayed and its graph is visible to other connections.
    /// </summary>
    [Fact]
    public async Task Initialize_CreatesGraphOnce()
    {
        await using (var context = database.CreateContext())
        {
            await AgeDatabase.InitializeAsync(context);
            await AgeDatabase.InitializeAsync(context);
        }

        await using var verificationContext = database.CreateContext();
        await verificationContext.Database.OpenConnectionAsync();

        var connection = verificationContext.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM ag_catalog.ag_graph WHERE name = 'prodexa'";

        Assert.Equal(1L, Assert.IsType<long>(await command.ExecuteScalarAsync()));
    }

    /// <summary>
    /// A parameterized multi-hop Cypher query returns the expected ancestor.
    /// Rolling back the transaction removes the vertices and relationships.
    /// </summary>
    [Fact]
    public async Task Cypher_TraversesProductionChainAndRollsBackWrites()
    {
        await using var context = database.CreateContext();
        await AgeDatabase.InitializeAsync(context);
        await context.Database.OpenConnectionAsync();

        var connection = (NpgsqlConnection)context.Database.GetDbConnection();

        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await AgeDatabase.PrepareSessionAsync(transaction);

            await using var create = new NpgsqlCommand("""
                SELECT * FROM ag_catalog.cypher('prodexa', $$
                    CREATE (:AgeSmokeObject {id: 'heat', smoke: true})
                        -[:AGE_SMOKE_DERIVED]->
                        (:AgeSmokeObject {id: 'billet', smoke: true})
                        -[:AGE_SMOKE_DERIVED]->
                        (:AgeSmokeObject {id: 'sheet', smoke: true})
                $$) AS (result ag_catalog.agtype)
                """, connection, transaction);

            await create.ExecuteNonQueryAsync();

            await using var query = new NpgsqlCommand("""
                SELECT result::text FROM ag_catalog.cypher('prodexa', $$
                    MATCH (ancestor:AgeSmokeObject)-[:AGE_SMOKE_DERIVED*2..2]->(product:AgeSmokeObject)
                    WHERE product.id = $id
                    RETURN ancestor.id
                $$, $1) AS (result ag_catalog.agtype)
                """, connection, transaction);

            // AGE accepts an agtype map as the third argument of a prepared Cypher query.
            // Unknown sends the serialized map in text format for server-side type inference.
            query.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Unknown, Value = """{"id":"sheet"}""" });
            await query.PrepareAsync();

            // The explicit agtype-to-text cast returns the unquoted scalar string.
            Assert.Equal("heat", Assert.IsType<string>(await query.ExecuteScalarAsync()));

            query.Parameters[0].Value = """{"id":"missing"}""";
            Assert.Null(await query.ExecuteScalarAsync());

            await transaction.RollbackAsync();
        }

        await using var verification = await connection.BeginTransactionAsync();
        await AgeDatabase.PrepareSessionAsync(verification);

        await using var count = new NpgsqlCommand("""
            SELECT result::text FROM ag_catalog.cypher('prodexa', $$
                MATCH (n) WHERE n.smoke = true
                RETURN count(n)
            $$) AS (result ag_catalog.agtype)
            """, connection, verification);

        Assert.Equal("0", Assert.IsType<string>(await count.ExecuteScalarAsync()));
        await verification.CommitAsync();
    }

    /// <summary>
    /// Relational and graph writes share an EF Core transaction and roll back together.
    /// Parameter values are bound rather than interpolated into Cypher.
    /// </summary>
    [Fact]
    public async Task Cypher_SharesRelationalTransaction()
    {
        var equipmentId = $"EQ-AGE-{Guid.NewGuid():N}";

        await using (var context = database.CreateContext())
        {
            await AgeDatabase.InitializeAsync(context);
            await using var transaction = await context.Database.BeginTransactionAsync();

            context.Equipment.Add(new EquipmentResource { Id = equipmentId });
            await context.SaveChangesAsync();

            var dbTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();
            await AgeDatabase.PrepareSessionAsync(dbTransaction);

            await using var create = new NpgsqlCommand("""
                SELECT result::text FROM ag_catalog.cypher('prodexa', $
                    CREATE (n:AgeSmokeEquipment)
                    SET n.id = $id
                    RETURN n.id
                $, $1) AS (result ag_catalog.agtype)
                """, dbTransaction.Connection, dbTransaction);

            create.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Unknown, Value = JsonSerializer.Serialize(new { id = equipmentId }) });
            await create.PrepareAsync();

            Assert.Equal(equipmentId, Assert.IsType<string>(await create.ExecuteScalarAsync()));
            Assert.True(await context.Equipment.AsNoTracking().AnyAsync(item => item.Id == equipmentId));

            await transaction.RollbackAsync();
        }

        await using var verificationContext = database.CreateContext();
        Assert.False(await verificationContext.Equipment.AsNoTracking().AnyAsync(item => item.Id == equipmentId));

        await using var verification = await verificationContext.Database.BeginTransactionAsync();
        var verificationTransaction = (NpgsqlTransaction)verification.GetDbTransaction();
        await AgeDatabase.PrepareSessionAsync(verificationTransaction);

        await using var query = new NpgsqlCommand("""
            SELECT result::text FROM ag_catalog.cypher('prodexa', $
                MATCH (n) WHERE n.id = $id
                RETURN count(n)
            $, $1) AS (result ag_catalog.agtype)
            """, verificationTransaction.Connection, verificationTransaction);

        query.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Unknown, Value = JsonSerializer.Serialize(new { id = equipmentId }) });
        await query.PrepareAsync();

        Assert.Equal("0", Assert.IsType<string>(await query.ExecuteScalarAsync()));
        await verification.CommitAsync();
    }
}
