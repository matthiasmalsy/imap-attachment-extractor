using Microsoft.Data.Sqlite;

namespace ImapAttachmentExtractor.Storage;

public enum ProcessingStatus
{
    Pending,
    Completed
}

public sealed record ProcessingRecord(string OutputPath, ProcessingStatus Status);

public sealed class ProcessingStateStore : IDisposable
{
    private readonly string _connectionString;

    public ProcessingStateStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath
        }.ToString();

        EnsureSchema();
    }

    public async Task<ProcessingRecord?> GetAsync(
        string messageId,
        string partId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT output_path, status
            FROM processed_attachments
            WHERE message_id = $messageId AND part_id = $partId;
            """;
        command.Parameters.AddWithValue("$messageId", messageId);
        command.Parameters.AddWithValue("$partId", partId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var statusText = reader.GetString(1);
        if (!Enum.TryParse<ProcessingStatus>(statusText, ignoreCase: false, out var status))
        {
            throw new InvalidDataException($"Unknown attachment processing status '{statusText}'.");
        }

        return new ProcessingRecord(reader.GetString(0), status);
    }

    public async Task<bool> TryReserveAsync(
        string messageId,
        string partId,
        string outputPath,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO processed_attachments (message_id, part_id, output_path, status)
            VALUES ($messageId, $partId, $outputPath, $status);
            """;
        command.Parameters.AddWithValue("$messageId", messageId);
        command.Parameters.AddWithValue("$partId", partId);
        command.Parameters.AddWithValue("$outputPath", Path.GetFullPath(outputPath));
        command.Parameters.AddWithValue("$status", ProcessingStatus.Pending.ToString());

        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task MarkCompletedAsync(
        string messageId,
        string partId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE processed_attachments
            SET status = $status
            WHERE message_id = $messageId AND part_id = $partId;
            """;
        command.Parameters.AddWithValue("$messageId", messageId);
        command.Parameters.AddWithValue("$partId", partId);
        command.Parameters.AddWithValue("$status", ProcessingStatus.Completed.ToString());

        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException(
                $"No processing reservation exists for Gmail message '{messageId}', part '{partId}'.");
        }
    }

    private void EnsureSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS processed_attachments (
                message_id TEXT NOT NULL,
                part_id TEXT NOT NULL,
                output_path TEXT NOT NULL UNIQUE,
                status TEXT NOT NULL CHECK (status IN ('Pending', 'Completed')),
                PRIMARY KEY (message_id, part_id)
            );
            """;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        using var connection = new SqliteConnection(_connectionString);
        SqliteConnection.ClearPool(connection);
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
