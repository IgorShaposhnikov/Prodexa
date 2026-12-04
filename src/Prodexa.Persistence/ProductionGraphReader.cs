using Npgsql;

namespace Prodexa.Persistence;

/// <summary>
/// Reads only canonical identifiers from the AGE projection using fixed Cypher statements.
/// </summary>
public static class ProductionGraphReader
{
    /// <summary>
    /// Checks that exactly one projected vertex exists for the requested object.
    /// </summary>
    public static async Task<bool> ContainsObjectAsync(NpgsqlTransaction transaction, string id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT object_id::text FROM ag_catalog.cypher('prodexa', $$
                MATCH (n:ProductionObject)
                WHERE n.id = $id
                RETURN n.id
                LIMIT 2
            $$, $1) AS (object_id ag_catalog.agtype)
            """;

        await using var command = await ProductionGraph.PrepareCommandAsync(transaction, sql, new { id }, cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
            return false;

        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("The AGE projection contains duplicate vertices.");
        }

        return true;
    }

    /// <summary>
    /// Reads one level of unseen edges in stable order. One extra row detects truncated traversal.
    /// The predicate is selected from fixed templates, never supplied by a client.
    /// </summary>
    public static async Task<List<GraphArc>> GetAdjacentAsync(NpgsqlTransaction transaction, GraphDirection direction, IReadOnlyCollection<string> frontier, IReadOnlyCollection<string> seen, CancellationToken cancellationToken)
    {
        var predicate = direction switch
        {
            GraphDirection.Outgoing => "a.id IN $frontier",
            GraphDirection.Incoming => "b.id IN $frontier",
            GraphDirection.Both => "(a.id IN $frontier OR b.id IN $frontier)",
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

        var sql = $$"""
            SELECT relation_id::text, source_id::text, target_id::text FROM ag_catalog.cypher('prodexa', $$
                MATCH (a:ProductionObject)-[r:OBJECT_RELATION]->(b:ProductionObject)
                WHERE {{predicate}} AND NOT (r.id IN $seen)
                RETURN r.id, a.id, b.id
                ORDER BY r.id
                LIMIT 501
            $$, $1) AS (relation_id ag_catalog.agtype, source_id ag_catalog.agtype, target_id ag_catalog.agtype)
            """;

        await using var command = await ProductionGraph.PrepareCommandAsync(transaction, sql, new { frontier, seen }, cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var result = new List<GraphArc>();

        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new GraphArc(reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return result;
    }
}
