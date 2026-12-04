using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Prodexa.Objects.Models;
using Prodexa.Persistence;

namespace Prodexa.Objects.Services;

/// <summary>
/// Traverses AGE one level at a time, then resolves the resulting IDs against the canonical model.
/// </summary>
public sealed class ObjectGraphService(ProdexaDbContext context)
{
    /// <summary>
    /// Reads a bounded, cycle-safe neighborhood using a consistent graph and relational snapshot.
    /// The root is included even when it has no relationships.
    /// </summary>
    public async Task<ObjectGraph?> GetGraphAsync(string id, int depth, GraphDirection direction, int limit, CancellationToken cancellationToken)
    {
        if (depth is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(depth));

        if (limit is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(limit));

        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await context.ProductionObjects.AnyAsync(item => item.Id == id, cancellationToken))
            return null;

        var dbTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();
        await AgeDatabase.PrepareSessionAsync(dbTransaction, cancellationToken);

        if (!await ProductionGraphReader.ContainsObjectAsync(dbTransaction, id, cancellationToken))
        {
            throw new InvalidOperationException("The production object is missing from the AGE projection.");
        }

        var objectIds = new HashSet<string>(StringComparer.Ordinal) { id };
        var arcs = new Dictionary<string, GraphArc>(StringComparer.Ordinal);
        var frontier = new List<string> { id };
        var truncated = false;

        for (var level = 0; level < depth && frontier.Count > 0; level++)
        {
            var adjacent = await ProductionGraphReader.GetAdjacentAsync(dbTransaction, direction, frontier, arcs.Keys, cancellationToken);
            var next = new List<string>();

            foreach (var arc in adjacent)
            {
                if (arcs.ContainsKey(arc.Id))
                {
                    throw new InvalidOperationException("The AGE projection contains duplicate relationships.");
                }

                if (arcs.Count == limit)
                {
                    truncated = true;
                    break;
                }

                arcs.Add(arc.Id, arc);

                if (objectIds.Add(arc.FromObjectId))
                {
                    next.Add(arc.FromObjectId);
                }

                if (objectIds.Add(arc.ToObjectId))
                {
                    next.Add(arc.ToObjectId);
                }
            }

            if (truncated)
                break;

            frontier = next;
        }

        var ids = objectIds.ToArray();
        var relationIds = arcs.Keys.ToArray();
        var objects = await context.ProductionObjects.AsNoTracking().Where(item => ids.Contains(item.Id))
            .OrderBy(item => item.Id).ToListAsync(cancellationToken);
        var relations = await context.ObjectRelations.AsNoTracking().Where(item => relationIds.Contains(item.Id))
            .OrderBy(item => item.Id).ToListAsync(cancellationToken);

        if (objects.Count != objectIds.Count || relations.Count != arcs.Count || relations.Any(item =>
            arcs[item.Id].FromObjectId != item.FromObjectId || arcs[item.Id].ToObjectId != item.ToObjectId))
        {
            throw new InvalidOperationException("The AGE projection does not match the canonical object model.");
        }

        await transaction.CommitAsync(cancellationToken);

        return new ObjectGraph
        {
            RootId = id,
            Depth = depth,
            Direction = direction.ToString().ToLowerInvariant(),
            Truncated = truncated,
            Objects = objects,
            Relations = relations
        };
    }
}
