using Microsoft.Data.Sqlite;

namespace AIChatko.Data;

/// <summary>Opens connections to the one SQLite file and creates the schema on first use.</summary>
public sealed class Database
{
    private readonly string connectionString;

    public Database(string path)
    {
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            DefaultTimeout = 5,
        }.ToString();

        using var connection = Open();
        connection.Exec("PRAGMA journal_mode = WAL");
        using var schema = new StreamReader(typeof(Database).Assembly.GetManifestResourceStream("schema.sql")!);
        using var migration = connection.BeginTransaction();
        connection.Exec(schema.ReadToEnd());
        migration.Commit();
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        connection.Exec("PRAGMA busy_timeout = 5000; PRAGMA secure_delete = ON"); // deleted text is overwritten
        return connection;
    }
}

public static class SqliteExtensions
{
    public static int Exec(this SqliteConnection connection, string sql, params (string Name, object? Value)[] values)
    {
        using var command = Command(connection, sql, values);
        return command.ExecuteNonQuery();
    }

    /// <summary>Returns the first column of the first row, or 0 when there is no row or the value is null.</summary>
    public static long Scalar(this SqliteConnection connection, string sql, params (string Name, object? Value)[] values)
    {
        using var command = Command(connection, sql, values);
        return command.ExecuteScalar() is long value ? value : 0;
    }

    public static List<T> Query<T>(this SqliteConnection connection, string sql, Func<SqliteDataReader, T> map,
        params (string Name, object? Value)[] values)
    {
        using var command = Command(connection, sql, values);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(map(reader));
        return rows;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, (string Name, object? Value)[] values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
