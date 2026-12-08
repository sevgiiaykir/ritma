using Npgsql;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Yalnızca verilen sağlayıcının (demo hesabı) randevularını ve müşterilerini tek işlemde siler.
/// Sağlayıcı kaydına ve başka sağlayıcıların verisine dokunmaz.
/// </summary>
public static class PostgresDemoReset
{
    public static async Task<(int Clients, int Appointments)> DeleteDataAsync(NpgsqlDataSource dataSource, Guid providerId)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var appointments = await DeleteAsync(connection, transaction, "DELETE FROM appointments WHERE provider_id = $1", providerId);
        var clients = await DeleteAsync(connection, transaction, "DELETE FROM clients WHERE provider_id = $1", providerId);

        await transaction.CommitAsync();
        return (clients, appointments);
    }

    private static async Task<int> DeleteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, Guid providerId)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter { Value = providerId });
        return await command.ExecuteNonQueryAsync();
    }
}
