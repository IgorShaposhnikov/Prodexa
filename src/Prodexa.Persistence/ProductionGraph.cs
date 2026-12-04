using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Prodexa.Core.Objects;

namespace Prodexa.Persistence;

/// <summary>
/// Maintains a minimal AGE projection of canonical production objects and relationships.
/// All writes participate in the caller's relational transaction.
/// </summary>
public static class ProductionGraph
{
    /// <summary>
    /// Serializes projection writers and startup reconciliation within this database.
    /// </summary>
    public static async Task AcquireWriteLockAsync(NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(6172391701)", transaction.Connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Projects objects before relationships, even if they appeared in reverse import order.
    /// Existing graph records with the same canonical identifiers are reused.
    /// </summary>
    public static async Task ProjectAsync(NpgsqlTransaction transaction, IReadOnlyList<ProductionObject> objects, IReadOnlyList<ObjectRelation> relations, CancellationToken cancellationToken)
    {
        if (objects.Count == 0 && relations.Count == 0)
            return;

        await AcquireWriteLockAsync(transaction, cancellationToken);
        await AgeDatabase.PrepareSessionAsync(transaction, cancellationToken);

        if (objects.Count > 0)
        {
            const string sql = """
                SELECT object_id::text FROM ag_catalog.cypher('prodexa', $$
                    UNWIND $items AS item
                    MERGE (n:ProductionObject {id: item.id})
                    RETURN n.id
                $$, $1) AS (object_id ag_catalog.agtype)
                """;

            await VerifyProjectionAsync(transaction, sql, new { items = objects.Select(item => new { id = item.Id }) },
                objects.Select(item => item.Id), cancellationToken);
        }

        if (relations.Count > 0)
        {
            const string sql = """
                SELECT relation_id::text FROM ag_catalog.cypher('prodexa', $$
                    UNWIND $items AS item
                    MATCH (a:ProductionObject), (b:ProductionObject)
                    WHERE a.id = item.source AND b.id = item.target
                    MERGE (a)-[r:OBJECT_RELATION {id: item.id}]->(b)
                    RETURN r.id
                $$, $1) AS (relation_id ag_catalog.agtype)
                """;

            var items = relations.Select(item => new { id = item.Id, source = item.FromObjectId, target = item.ToObjectId });
            await VerifyProjectionAsync(transaction, sql, new { items }, relations.Select(item => item.Id), cancellationToken);
        }
    }

    /// <summary>
    /// Creates a prepared Cypher command whose only variable input is a serialized agtype map.
    /// Callers supply fixed SQL templates, never client-generated query text.
    /// </summary>
    internal static async Task<NpgsqlCommand> PrepareCommandAsync(NpgsqlTransaction transaction, string sql, object parameters, CancellationToken cancellationToken)
    {
        var command = new NpgsqlCommand(sql, transaction.Connection, transaction);

        try
        {
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Unknown, Value = JsonSerializer.Serialize(parameters) });
            await command.PrepareAsync(cancellationToken);
            return command;
        }
        catch
        {
            await command.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Detects missing endpoints or duplicate graph records rather than committing a partial projection.
    /// </summary>
    private static async Task VerifyProjectionAsync(NpgsqlTransaction transaction, string sql, object parameters, IEnumerable<string> expectedIds, CancellationToken cancellationToken)
    {
        var remaining = expectedIds.ToHashSet(StringComparer.Ordinal);

        await using var command = await PrepareCommandAsync(transaction, sql, parameters, cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            if (!remaining.Remove(reader.GetString(0)))
            {
                throw new InvalidOperationException("The AGE projection returned a duplicate or unexpected identifier.");
            }
        }

        if (remaining.Count > 0)
        {
            throw new InvalidOperationException("The AGE projection is incomplete. A referenced graph object may be missing.");
        }
    }
}
