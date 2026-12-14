public sealed class VoiceSynthesisEngineRepository(DatabaseService databaseService)
{
    private readonly DatabaseService _db = databaseService;
    public const uint StandardPrice = 1400;

    public async Task<List<VoiceSynthesisEngine>> GetAllAsync()
    {
        const string query = """
            SELECT EngineId, Name, Description, Price, IsActive
            FROM VoiceSynthesisEngines
            ORDER BY EngineId;
            """;

        return await _db.QueryAsync(query, MapEngine);
    }

    public Task<int> CreateAsync(
        string name,
        string description)
    {
        const string query = """
            INSERT INTO VoiceSynthesisEngines (Name, Description, Price)
            VALUES (@Name, @Description, @Price);
            """;

        return _db.ExecuteNonQueryAsync(
            query,
            [
                DatabaseService.CreateParameter("@Name", name),
                DatabaseService.CreateParameter("@Description", description),
                DatabaseService.CreateParameter("@Price", StandardPrice)
            ]);
    }

    public Task<int> UpdateAsync(
        uint engineId,
        string name,
        string description,
        bool isActive)
    {
        const string query = """
            UPDATE VoiceSynthesisEngines
            SET Name = @Name,
                Description = @Description,
                Price = @Price,
                IsActive = @IsActive
            WHERE EngineId = @EngineId;
            """;

        return _db.ExecuteNonQueryAsync(
            query,
            [
                DatabaseService.CreateParameter("@EngineId", engineId),
                DatabaseService.CreateParameter("@Name", name),
                DatabaseService.CreateParameter("@Description", description),
                DatabaseService.CreateParameter("@Price", StandardPrice),
                DatabaseService.CreateParameter("@IsActive", isActive)
            ]);
    }

    // Deletion is logical: the engine is hidden from sale while its identity
    // remains available for existing ownership records and profile display.
    public Task<int> DeactivateAsync(uint engineId)
    {
        const string query = """
            UPDATE VoiceSynthesisEngines
            SET IsActive = FALSE
            WHERE EngineId = @EngineId AND IsActive = TRUE;
            """;

        return _db.ExecuteNonQueryAsync(
            query,
            [DatabaseService.CreateParameter("@EngineId", engineId)]);
    }

    public async Task<VoiceEngineDeletionResult> DeleteAsync(uint engineId)
    {
        await using var connection = _db.GetConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            var owners = new List<(ulong UserId, bool WasPrimary)>();
            const string ownersQuery = """
                SELECT ue.UserId
                FROM UserVoiceSynthesisEngines ue
                WHERE ue.EngineId = @EngineId
                ORDER BY ue.UserId;
                """;
            await using (var command = new MySqlConnector.MySqlCommand(ownersQuery, connection, transaction))
            {
                command.Parameters.Add(DatabaseService.CreateParameter("@EngineId", engineId));
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    owners.Add((reader.GetUInt64("UserId"), false));
            }

            // Lock user rows in a stable order, matching acquisition operations.
            foreach (var owner in owners.ToArray())
            {
                const string lockUserQuery = """
                    SELECT UserId FROM Users WHERE UserId = @UserId FOR UPDATE;
                    """;
                await _db.ExecuteScalarAsync(
                    connection, transaction, lockUserQuery,
                    [DatabaseService.CreateParameter("@UserId", owner.UserId)]);

                const string primaryQuery = """
                    SELECT PrimaryEngineId
                    FROM UserVoiceSynthesisEnginePreferences
                    WHERE UserId = @UserId
                    FOR UPDATE;
                    """;
                object? primaryId = await _db.ExecuteScalarAsync(
                    connection, transaction, primaryQuery,
                    [DatabaseService.CreateParameter("@UserId", owner.UserId)]);
                int ownerIndex = owners.FindIndex(item => item.UserId == owner.UserId);
                owners[ownerIndex] = (owner.UserId,
                    primaryId is not null && Convert.ToUInt32(primaryId) == engineId);
            }

            const string deleteQuery = """
                DELETE FROM VoiceSynthesisEngines
                WHERE EngineId = @EngineId;
                """;
            int deleted = await _db.ExecuteNonQueryAsync(
                connection, transaction, deleteQuery,
                [DatabaseService.CreateParameter("@EngineId", engineId)]);
            if (deleted == 0)
            {
                await transaction.RollbackAsync();
                return new(false, 0, 0);
            }

            int promotedCount = 0;
            foreach (var owner in owners.Where(owner => owner.WasPrimary))
            {
                const string nextPrimaryQuery = """
                    SELECT EngineId
                    FROM UserVoiceSynthesisEngines
                    WHERE UserId = @UserId
                    ORDER BY AcquiredAt, EngineId
                    LIMIT 1
                    FOR UPDATE;
                    """;
                object? nextPrimary = await _db.ExecuteScalarAsync(
                    connection, transaction, nextPrimaryQuery,
                    [DatabaseService.CreateParameter("@UserId", owner.UserId)]);

                if (nextPrimary is null)
                    continue;

                const string setPrimaryQuery = """
                    INSERT INTO UserVoiceSynthesisEnginePreferences (UserId, PrimaryEngineId)
                    VALUES (@UserId, @EngineId)
                    ON DUPLICATE KEY UPDATE PrimaryEngineId = @EngineId;
                    """;
                await _db.ExecuteNonQueryAsync(
                    connection, transaction, setPrimaryQuery,
                    [
                        DatabaseService.CreateParameter("@UserId", owner.UserId),
                        DatabaseService.CreateParameter("@EngineId", Convert.ToUInt32(nextPrimary))
                    ]);
                promotedCount++;
            }

            await transaction.CommitAsync();
            return new(deleted == 1, deleted == 1 ? owners.Count : 0, deleted == 1 ? promotedCount : 0);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private static VoiceSynthesisEngine MapEngine(MySqlConnector.MySqlDataReader reader) => new()
    {
        EngineId = reader.GetUInt32("EngineId"),
        Name = reader.GetString("Name"),
        Description = reader.GetString("Description"),
        Price = reader.GetUInt32("Price"),
        IsActive = reader.GetBoolean("IsActive")
    };
}
