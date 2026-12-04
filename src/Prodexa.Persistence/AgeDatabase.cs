using System.Data.Common;
using Microsoft.EntityFrameworkCore;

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
        await context.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            var connection = context.Database.GetDbConnection();
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            await ExecuteAsync(transaction, "SELECT pg_advisory_xact_lock(6172391701)", cancellationToken);
            await ExecuteAsync(transaction, "CREATE EXTENSION IF NOT EXISTS age", cancellationToken);
            await PrepareSessionAsync(transaction, cancellationToken);
            await ExecuteAsync(transaction, """
                SELECT ag_catalog.create_graph('prodexa')
                WHERE NOT EXISTS (
                    SELECT 1 FROM ag_catalog.ag_graph WHERE name = 'prodexa'
                )
                """, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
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
