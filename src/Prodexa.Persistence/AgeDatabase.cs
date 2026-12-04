using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Prodexa.Persistence;

/// <summary>
/// Initializes the AGE extension and the production graph in the same database as the relational model.
/// </summary>
public static class AgeDatabase
{
    /// <summary>
    /// Installs AGE and creates the graph once. Concurrent startup attempts are serialized
    /// using a transaction-scoped advisory lock. The database role must have installation privileges.
    /// </summary>
    public static async Task InitializeAsync(ProdexaDbContext context, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var dbTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();

        await ProductionGraph.AcquireWriteLockAsync(dbTransaction, cancellationToken);
        await ExecuteAsync(dbTransaction, "CREATE EXTENSION IF NOT EXISTS age", cancellationToken);
        await PrepareSessionAsync(dbTransaction, cancellationToken);
        await ExecuteAsync(dbTransaction, """
            SELECT ag_catalog.create_graph('prodexa')
            WHERE NOT EXISTS (
                SELECT 1 FROM ag_catalog.ag_graph WHERE name = 'prodexa'
            )
            """, cancellationToken);

        await ExecuteAsync(dbTransaction, """
            SELECT ag_catalog.create_vlabel('prodexa', 'ProductionObject')
            WHERE NOT EXISTS (
                SELECT 1 FROM ag_catalog.ag_label AS l JOIN ag_catalog.ag_graph AS g ON l.graph = g.graphid
                WHERE g.name = 'prodexa' AND l.name = 'ProductionObject'
            )
            """, cancellationToken);

        await ExecuteAsync(dbTransaction, """
            SELECT ag_catalog.create_elabel('prodexa', 'OBJECT_RELATION')
            WHERE NOT EXISTS (
                SELECT 1 FROM ag_catalog.ag_label AS l JOIN ag_catalog.ag_graph AS g ON l.graph = g.graphid
                WHERE g.name = 'prodexa' AND l.name = 'OBJECT_RELATION'
            )
            """, cancellationToken);

        await ReconcileAsync(context, dbTransaction, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Reconciles existing append-only relational data when upgrading a database.
    /// Objects must be projected before any relationships.
    /// </summary>
    private static async Task ReconcileAsync(ProdexaDbContext context, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        const int batchSize = 500;

        for (var offset = 0; ; offset += batchSize)
        {
            var objects = await context.ProductionObjects.AsNoTracking().OrderBy(item => item.Id)
                .Skip(offset).Take(batchSize).ToListAsync(cancellationToken);

            if (objects.Count == 0)
                break;

            await ProductionGraph.ProjectAsync(transaction, objects, [], cancellationToken);
        }

        for (var offset = 0; ; offset += batchSize)
        {
            var relations = await context.ObjectRelations.AsNoTracking().OrderBy(item => item.Id)
                .Skip(offset).Take(batchSize).ToListAsync(cancellationToken);

            if (relations.Count == 0)
                break;

            await ProductionGraph.ProjectAsync(transaction, [], relations, cancellationToken);
        }
    }

    /// <summary>
    /// Enables Cypher on the transaction's physical connection. The search path is local
    /// to the transaction so it cannot leak into subsequent relational queries.
    /// </summary>
    public static async Task PrepareSessionAsync(DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(transaction, "LOAD 'age'", cancellationToken);
        await ExecuteAsync(transaction, """SET LOCAL search_path = ag_catalog, "$user", public""", cancellationToken);
    }

    /// <summary>
    /// Executes a fixed initialization statement on the current transaction.
    /// </summary>
    private static async Task ExecuteAsync(DbTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
