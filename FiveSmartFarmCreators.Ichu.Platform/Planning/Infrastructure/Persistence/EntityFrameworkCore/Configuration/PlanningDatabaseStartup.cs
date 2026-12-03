using FiveSmartFarmCreators.Ichu.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

public static class PlanningDatabaseStartup
{
    private const string InitialMigration = "20261203143437_InitialPlanning";

    public static async Task MigrateAsync(AppDbContext context)
    {
        try
        {
            await context.Database.MigrateAsync();
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.DuplicateTable)
        {
            if (!await ReconcileInitialMigrationAsync(context))
            {
                throw;
            }

            await context.Database.MigrateAsync();
        }
    }

    private static async Task<bool> ReconcileInitialMigrationAsync(AppDbContext context)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync("LOCK TABLE \"__EFMigrationsHistory\" IN ACCESS EXCLUSIVE MODE");
        var pending = await context.Database.GetPendingMigrationsAsync();
        if (pending.FirstOrDefault() != InitialMigration)
        {
            return false;
        }

        var expected = context.Model.GetRelationalModel().Tables.Where(table => table.Schema == "planning").ToArray();
        if (expected.Length != 7)
        {
            return false;
        }

        foreach (var table in expected)
        {
            var columns = await context.Database.SqlQuery<string>($"""
                SELECT format('%s %s %s', a.attname, pg_catalog.format_type(a.atttypid, a.atttypmod), a.attnotnull) AS "Value"
                FROM pg_catalog.pg_attribute a
                JOIN pg_catalog.pg_class c ON c.oid = a.attrelid
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'planning' AND c.relname = {table.Name} AND c.relkind = 'r'
                    AND a.attnum > 0 AND NOT a.attisdropped
                """).ToListAsync();
            var expectedColumns = table.Columns.Select(column => $"{column.Name} {column.StoreType} {(column.IsNullable ? "f" : "t")}");
            if (!columns.ToHashSet(StringComparer.Ordinal).SetEquals(expectedColumns))
            {
                return false;
            }

            var constraints = await context.Database.SqlQuery<string>($"""
                SELECT con.conname AS "Value"
                FROM pg_catalog.pg_constraint con
                JOIN pg_catalog.pg_class c ON c.oid = con.conrelid
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'planning' AND c.relname = {table.Name}
                """).ToListAsync();
            var expectedConstraints = table.ForeignKeyConstraints.Select(key => key.Name)
                .Concat(table.UniqueConstraints.Select(key => key.Name));
            if (!expectedConstraints.All(constraints.Contains))
            {
                return false;
            }
        }

        const string productVersion = "10.0.14";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ({InitialMigration}, {productVersion}) ON CONFLICT ("MigrationId") DO NOTHING
            """);
        await transaction.CommitAsync();
        return true;
    }
}
