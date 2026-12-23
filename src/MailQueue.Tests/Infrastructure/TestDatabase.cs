using Microsoft.Data.SqlClient;

namespace Our.Umbraco.MailQueue.Tests.Infrastructure;

/// <summary>An empty database for one test run: SQLite, or SQL Server when asked for.</summary>
/// <remarks>
///     <c>MAILQUEUE_TEST_DATABASE</c> is <c>sqlite</c> (the default) or <c>sqlserver</c>. For the latter,
///     <c>MAILQUEUE_TEST_SQLSERVER</c> is a connection string without a database, by default LocalDB. The
///     two run as separate processes, because Umbraco keeps static state.
/// </remarks>
public sealed class TestDatabase : IDisposable
{
    private readonly string? _masterConnectionString;
    private readonly string _name = $"MailQueueTests_{Guid.NewGuid():N}";

    public TestDatabase(string directory)
    {
        if (IsSqlServer is false)
        {
            ProviderName = "Microsoft.Data.Sqlite";
            ConnectionString = $"Data Source={Path.Combine(directory, "Umbraco.sqlite.db")};Foreign Keys=True;Pooling=True";
            return;
        }

        string server = Environment.GetEnvironmentVariable("MAILQUEUE_TEST_SQLSERVER")
                        ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true";

        _masterConnectionString = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" }.ConnectionString;
        ProviderName = "Microsoft.Data.SqlClient";
        ConnectionString = new SqlConnectionStringBuilder(server) { InitialCatalog = _name }.ConnectionString;
        Execute($"CREATE DATABASE [{_name}]");
    }

    public static bool IsSqlServer { get; } = string.Equals(
        Environment.GetEnvironmentVariable("MAILQUEUE_TEST_DATABASE"),
        "sqlserver",
        StringComparison.OrdinalIgnoreCase);

    public string ProviderName { get; }

    public string ConnectionString { get; }

    /// <summary>Drops only the database this instance created; its name contains a new GUID.</summary>
    public void Dispose()
    {
        if (_masterConnectionString is not null)
        {
            SqlConnection.ClearAllPools();
            Execute($"ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_name}]");
        }
    }

    private void Execute(string sql)
    {
        using var connection = new SqlConnection(_masterConnectionString);
        connection.Open();
        using SqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
