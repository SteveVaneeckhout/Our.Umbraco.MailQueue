using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>Owns the SQLite migrations. See <c>docs/development.md</c> for how to add one.</summary>
public sealed class SqliteMailQueueDbContext(DbContextOptions<SqliteMailQueueDbContext> options)
    : MailQueueDbContext(options)
{
    internal static DbContextOptions<SqliteMailQueueDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<SqliteMailQueueDbContext>()
            .UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable(MigrationsHistory.Table))
            .Options;
}

/// <summary>Owns the SQL Server migrations.</summary>
public sealed class SqlServerMailQueueDbContext(DbContextOptions<SqlServerMailQueueDbContext> options)
    : MailQueueDbContext(options)
{
    internal static DbContextOptions<SqlServerMailQueueDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<SqlServerMailQueueDbContext>()
            .UseSqlServer(connectionString, sqlServer => sqlServer.MigrationsHistoryTable(MigrationsHistory.Table))
            .Options;
}

internal static class MigrationsHistory
{
    /// <summary>Not EF Core's default name: Umbraco's own migrations already use that table.</summary>
    public const string Table = "mailQueueMigrationsHistory";
}

/// <summary>For <c>dotnet ef</c> only. It never connects, so the connection strings do not have to exist.</summary>
internal sealed class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<SqliteMailQueueDbContext>
{
    public SqliteMailQueueDbContext CreateDbContext(string[] args) =>
        new(SqliteMailQueueDbContext.CreateOptions("Data Source=design-time.db"));
}

/// <inheritdoc cref="SqliteDesignTimeFactory" />
internal sealed class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<SqlServerMailQueueDbContext>
{
    public SqlServerMailQueueDbContext CreateDbContext(string[] args) =>
        new(SqlServerMailQueueDbContext.CreateOptions("Server=.;Database=DesignTime;Integrated Security=true"));
}
