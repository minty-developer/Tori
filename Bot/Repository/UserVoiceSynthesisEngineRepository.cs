using MySqlConnector;

public sealed class UserVoiceSynthesisEngineRepository(DatabaseService databaseService)
{
    private readonly DatabaseService _db = databaseService;

    public Task<List<OwnedVoiceSynthesisEngine>> GetOwnedAsync(ulong userId)
    {
        const string query = """
            SELECT e.EngineId, e.Name, e.Description, e.IsActive,
                   ue.PricePaid, ue.AcquiredAt,
                   COALESCE(p.PrimaryEngineId = e.EngineId, FALSE) AS IsPrimary
            FROM UserVoiceSynthesisEngines ue
            INNER JOIN VoiceSynthesisEngines e ON e.EngineId = ue.EngineId
            LEFT JOIN UserVoiceSynthesisEnginePreferences p ON p.UserId = ue.UserId
            WHERE ue.UserId = @UserId
            ORDER BY ue.AcquiredAt, e.EngineId;
            """;

        return _db.QueryAsync(
            query,
            reader => new OwnedVoiceSynthesisEngine
            {
                EngineId = reader.GetUInt32("EngineId"),
                Name = reader.GetString("Name"),
                Description = reader.GetString("Description"),
                IsActive = reader.GetBoolean("IsActive"),
                PricePaid = reader.GetUInt32("PricePaid"),
                AcquiredAt = reader.GetDateTime("AcquiredAt"),
                IsPrimary = reader.GetBoolean("IsPrimary")
            },
            [DatabaseService.CreateParameter("@UserId", userId)]);
    }

    public Task<List<VoiceSynthesisEngine>> GetAvailableAsync(ulong userId)
    {
        const string query = """
            SELECT e.EngineId, e.Name, e.Description,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM UserVoiceSynthesisEngines owned
                       WHERE owned.UserId = @UserId
                   ) THEN e.Price ELSE 0 END AS Price,
                   e.IsActive
            FROM VoiceSynthesisEngines e
            WHERE e.IsActive = TRUE
              AND NOT EXISTS (
                  SELECT 1 FROM UserVoiceSynthesisEngines alreadyOwned
                  WHERE alreadyOwned.UserId = @UserId
                    AND alreadyOwned.EngineId = e.EngineId
              )
            ORDER BY e.Name;
            """;

        return _db.QueryAsync(
            query,
            reader => new VoiceSynthesisEngine
            {
                EngineId = reader.GetUInt32("EngineId"),
                Name = reader.GetString("Name"),
                Description = reader.GetString("Description"),
                Price = reader.GetUInt32("Price"),
                IsActive = reader.GetBoolean("IsActive")
            },
            [DatabaseService.CreateParameter("@UserId", userId)]);
    }

    public async Task<OwnedEngineRemovalResult> RemoveOwnedAsync(
        ulong userId,
        uint engineId)
    {
        await using var connection = _db.GetConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            const string lockUserQuery = """
                SELECT UserId FROM Users WHERE UserId = @UserId FOR UPDATE;
                """;
            object? user = await _db.ExecuteScalarAsync(
                connection, transaction, lockUserQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            if (user is null)
            {
                await transaction.RollbackAsync();
                return new(false, null, false, false);
            }

            const string isPrimaryQuery = """
                SELECT PrimaryEngineId
                FROM UserVoiceSynthesisEnginePreferences
                WHERE UserId = @UserId
                FOR UPDATE;
                """;
            object? primaryResult = await _db.ExecuteScalarAsync(
                connection, transaction, isPrimaryQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            bool wasPrimary = primaryResult is not null &&
                Convert.ToUInt32(primaryResult) == engineId;

            const string deleteOwnedQuery = """
                DELETE FROM UserVoiceSynthesisEngines
                WHERE UserId = @UserId AND EngineId = @EngineId;
                """;
            int removed = await _db.ExecuteNonQueryAsync(
                connection, transaction, deleteOwnedQuery,
                [
                    DatabaseService.CreateParameter("@UserId", userId),
                    DatabaseService.CreateParameter("@EngineId", engineId)
                ]);
            if (removed == 0)
            {
                await transaction.RollbackAsync();
                return new(false, null, false, false);
            }

            uint? promotedEngineId = null;
            if (wasPrimary)
            {
                const string nextPrimaryQuery = """
                    SELECT EngineId
                    FROM UserVoiceSynthesisEngines
                    WHERE UserId = @UserId
                    ORDER BY AcquiredAt, EngineId
                    LIMIT 1;
                    """;
                object? nextPrimary = await _db.ExecuteScalarAsync(
                    connection, transaction, nextPrimaryQuery,
                    [DatabaseService.CreateParameter("@UserId", userId)]);

                if (nextPrimary is not null)
                {
                    promotedEngineId = Convert.ToUInt32(nextPrimary);
                    const string updatePrimaryQuery = """
                        INSERT INTO UserVoiceSynthesisEnginePreferences (UserId, PrimaryEngineId)
                        VALUES (@UserId, @EngineId)
                        ON DUPLICATE KEY UPDATE PrimaryEngineId = @EngineId;
                        """;
                    await _db.ExecuteNonQueryAsync(
                        connection, transaction, updatePrimaryQuery,
                        [
                            DatabaseService.CreateParameter("@UserId", userId),
                            DatabaseService.CreateParameter("@EngineId", promotedEngineId.Value)
                        ]);
                }
            }

            const string remainingCountQuery = """
                SELECT COUNT(*)
                FROM UserVoiceSynthesisEngines
                WHERE UserId = @UserId;
                """;
            object? remainingResult = await _db.ExecuteScalarAsync(
                connection, transaction, remainingCountQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            bool hasRemainingEngines = Convert.ToInt64(remainingResult) > 0;

            await transaction.CommitAsync();
            return new(true, promotedEngineId, wasPrimary, hasRemainingEngines);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> SetPrimaryAsync(ulong userId, uint engineId)
    {
        await using var connection = _db.GetConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            const string lockUserQuery = """
                SELECT UserId FROM Users WHERE UserId = @UserId FOR UPDATE;
                """;
            object? user = await _db.ExecuteScalarAsync(
                connection, transaction, lockUserQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            if (user is null)
            {
                await transaction.RollbackAsync();
                return false;
            }

            const string ownedQuery = """
                SELECT 1 FROM UserVoiceSynthesisEngines
                WHERE UserId = @UserId AND EngineId = @EngineId;
                """;
            object? owned = await _db.ExecuteScalarAsync(
                connection, transaction, ownedQuery,
                [
                    DatabaseService.CreateParameter("@UserId", userId),
                    DatabaseService.CreateParameter("@EngineId", engineId)
                ]);
            if (owned is null)
            {
                await transaction.RollbackAsync();
                return false;
            }

            const string setPrimaryQuery = """
                INSERT INTO UserVoiceSynthesisEnginePreferences (UserId, PrimaryEngineId)
                VALUES (@UserId, @EngineId)
                ON DUPLICATE KEY UPDATE PrimaryEngineId = @EngineId;
                """;
            await _db.ExecuteNonQueryAsync(
                connection, transaction, setPrimaryQuery,
                [
                    DatabaseService.CreateParameter("@UserId", userId),
                    DatabaseService.CreateParameter("@EngineId", engineId)
                ]);

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<VoiceEngineAcquisition> AcquireAsync(
        ulong userId,
        uint engineId)
    {
        await using var connection = _db.GetConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            // Ensure there is a row to lock, then serialize acquisitions by user.
            const string ensureUserQuery = """
                INSERT IGNORE INTO Users (UserId)
                VALUES (@UserId);
                """;
            await _db.ExecuteNonQueryAsync(
                connection, transaction, ensureUserQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);

            const string userQuery = """
                SELECT Points
                FROM Users
                WHERE UserId = @UserId
                FOR UPDATE;
                """;
            object? pointsResult = await _db.ExecuteScalarAsync(
                connection, transaction, userQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            int points = Convert.ToInt32(pointsResult);

            const string engineQuery = """
                SELECT Price, IsActive
                FROM VoiceSynthesisEngines
                WHERE EngineId = @EngineId
                FOR UPDATE;
                """;
            uint price;
            bool isActive;
            await using (var command = new MySqlCommand(engineQuery, connection, transaction))
            {
                command.Parameters.Add(DatabaseService.CreateParameter("@EngineId", engineId));
                await using var reader = await command.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await transaction.RollbackAsync();
                    return new() { Status = VoiceEngineAcquisitionStatus.EngineNotFound, RemainingPoints = points };
                }
                price = reader.GetUInt32("Price");
                isActive = reader.GetBoolean("IsActive");
            }

            if (!isActive)
            {
                await transaction.RollbackAsync();
                return new() { Status = VoiceEngineAcquisitionStatus.EngineNotForSale, RemainingPoints = points };
            }

            const string ownedCountQuery = """
                SELECT COUNT(*)
                FROM UserVoiceSynthesisEngines
                WHERE UserId = @UserId;
                """;
            object? ownedCountResult = await _db.ExecuteScalarAsync(
                connection, transaction, ownedCountQuery,
                [DatabaseService.CreateParameter("@UserId", userId)]);
            long ownedCount = Convert.ToInt64(ownedCountResult);

            const string alreadyOwnedQuery = """
                SELECT 1
                FROM UserVoiceSynthesisEngines
                WHERE UserId = @UserId AND EngineId = @EngineId;
                """;
            object? alreadyOwned = await _db.ExecuteScalarAsync(
                connection, transaction, alreadyOwnedQuery,
                [
                    DatabaseService.CreateParameter("@UserId", userId),
                    DatabaseService.CreateParameter("@EngineId", engineId)
                ]);
            if (alreadyOwned is not null)
            {
                await transaction.RollbackAsync();
                return new() { Status = VoiceEngineAcquisitionStatus.AlreadyOwned, RemainingPoints = points };
            }

            // Ownership is the free-first-engine marker. If every ownership row
            // was removed, the next acquisition is free again by design.
            uint pricePaid = ownedCount == 0 ? 0 : price;
            if (ownedCount > 0 && price == 0)
            {
                await transaction.RollbackAsync();
                return new() { Status = VoiceEngineAcquisitionStatus.EngineNotForSale, RemainingPoints = points };
            }

            if (pricePaid > int.MaxValue || points < (int)pricePaid)
            {
                await transaction.RollbackAsync();
                return new() { Status = VoiceEngineAcquisitionStatus.InsufficientPoints, RemainingPoints = points };
            }

            if (pricePaid > 0)
            {
                const string chargeQuery = """
                    UPDATE Users
                    SET Points = Points - @Price
                    WHERE UserId = @UserId AND Points >= @Price;
                    """;
                int charged = await _db.ExecuteNonQueryAsync(
                    connection, transaction, chargeQuery,
                    [
                        DatabaseService.CreateParameter("@Price", pricePaid),
                        DatabaseService.CreateParameter("@UserId", userId)
                    ]);
                if (charged != 1)
                {
                    await transaction.RollbackAsync();
                    return new() { Status = VoiceEngineAcquisitionStatus.InsufficientPoints, RemainingPoints = points };
                }
                points -= (int)pricePaid;
            }

            const string addOwnershipQuery = """
                INSERT INTO UserVoiceSynthesisEngines (UserId, EngineId, PricePaid)
                VALUES (@UserId, @EngineId, @PricePaid);
                """;
            await _db.ExecuteNonQueryAsync(
                connection, transaction, addOwnershipQuery,
                [
                    DatabaseService.CreateParameter("@UserId", userId),
                    DatabaseService.CreateParameter("@EngineId", engineId),
                    DatabaseService.CreateParameter("@PricePaid", pricePaid)
                ]);

            if (ownedCount == 0)
            {
                const string assignInitialPrimaryQuery = """
                    INSERT INTO UserVoiceSynthesisEnginePreferences (UserId, PrimaryEngineId)
                    VALUES (@UserId, @EngineId)
                    ON DUPLICATE KEY UPDATE PrimaryEngineId = @EngineId;
                    """;
                await _db.ExecuteNonQueryAsync(
                    connection, transaction, assignInitialPrimaryQuery,
                    [
                        DatabaseService.CreateParameter("@UserId", userId),
                        DatabaseService.CreateParameter("@EngineId", engineId)
                    ]);
            }

            await transaction.CommitAsync();
            return new()
            {
                Status = ownedCount == 0
                    ? VoiceEngineAcquisitionStatus.FreeFirstEngine
                    : VoiceEngineAcquisitionStatus.Purchased,
                RemainingPoints = points,
                PricePaid = pricePaid
            };
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
