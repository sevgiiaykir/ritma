using Npgsql;
using NpgsqlTypes;
using Ritma.Core;
using Ritma.Core.Data;
using Ritma.Core.Model;

namespace Ritma.Infrastructure.Postgres;

public sealed class PostgresAppointmentStore(NpgsqlDataSource dataSource) : IAppointmentStore
{
    private const string Columns =
        "id, provider_id, client_id, start_at, end_at, status, source, cancel_token, cancelled_at, cancelled_by, created_at, " +
        "booked_name, booked_email";

    public async Task AddAsync(Appointment appointment)
    {
        await using var command = dataSource.CreateCommand(
            $"INSERT INTO appointments ({Columns}) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13)");
        AddParameters(command, appointment);
        await PostgresErrors.ExecuteAsync(command);
    }

    public async Task<Appointment?> FindAsync(Guid providerId, Guid id) =>
        (await QueryAsync("WHERE provider_id = $1 AND id = $2", providerId, id)).FirstOrDefault();

    // İptal linki sağlayıcıyı bilmeden gelir; anahtar tahmin edilemez ve benzersizdir.
    public async Task<Appointment?> FindByCancelTokenAsync(string token) =>
        (await QueryAsync("WHERE cancel_token = $1", token)).FirstOrDefault();

    public Task<IReadOnlyList<Appointment>> ListAsync(Guid providerId, DateTimeOffset from, DateTimeOffset toExclusive) =>
        QueryAsync(
            "WHERE provider_id = $1 AND start_at >= $2 AND start_at < $3 ORDER BY start_at",
            providerId, from.ToUniversalTime(), toExclusive.ToUniversalTime());

    public Task<IReadOnlyList<Appointment>> ListByClientAsync(Guid providerId, Guid clientId) =>
        QueryAsync("WHERE provider_id = $1 AND client_id = $2 ORDER BY start_at", providerId, clientId);

    public async Task UpdateAsync(Appointment appointment)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE appointments SET client_id = $3, start_at = $4, end_at = $5, status = $6, source = $7, " +
            "cancel_token = $8, cancelled_at = $9, cancelled_by = $10, created_at = $11, booked_name = $12, booked_email = $13 " +
            "WHERE id = $1 AND provider_id = $2");
        AddParameters(command, appointment);
        if (await PostgresErrors.ExecuteAsync(command) == 0)
        {
            throw new InvalidOperationException("Güncellenecek randevu bulunamadı.");
        }
    }

    private async Task<IReadOnlyList<Appointment>> QueryAsync(string clause, params object[] values)
    {
        await using var command = dataSource.CreateCommand($"SELECT {Columns} FROM appointments {clause}");
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        var result = new List<Appointment>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new Appointment
            {
                Id = reader.GetGuid(0),
                ProviderId = reader.GetGuid(1),
                ClientId = reader.GetGuid(2),
                Start = ReadTime(reader, 3),
                End = ReadTime(reader, 4),
                Status = Enum.Parse<AppointmentStatus>(reader.GetString(5)),
                Source = Enum.Parse<AppointmentSource>(reader.GetString(6)),
                CancelToken = reader.GetString(7),
                CancelledAt = reader.IsDBNull(8) ? null : ReadTime(reader, 8),
                CancelledBy = reader.IsDBNull(9) ? null : Enum.Parse<CancelledBy>(reader.GetString(9)),
                CreatedAt = ReadTime(reader, 10),
                BookedName = reader.IsDBNull(11) ? null : reader.GetString(11),
                BookedEmail = reader.IsDBNull(12) ? null : reader.GetString(12),
            });
        }

        return result;
    }

    private static DateTimeOffset ReadTime(NpgsqlDataReader reader, int ordinal) =>
        RitmaTime.ToLocal(reader.GetFieldValue<DateTimeOffset>(ordinal));

    private static void AddParameters(NpgsqlCommand command, Appointment appointment)
    {
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.Id });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.ProviderId });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.ClientId });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.Start.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.End.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.Status.ToString() });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.Source.ToString() });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.CancelToken });
        command.Parameters.Add(new NpgsqlParameter
        {
            Value = (object?)appointment.CancelledAt?.ToUniversalTime() ?? DBNull.Value,
            NpgsqlDbType = NpgsqlDbType.TimestampTz,
        });
        command.Parameters.Add(new NpgsqlParameter
        {
            Value = (object?)appointment.CancelledBy?.ToString() ?? DBNull.Value,
            NpgsqlDbType = NpgsqlDbType.Text,
        });
        command.Parameters.Add(new NpgsqlParameter { Value = appointment.CreatedAt.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)appointment.BookedName ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)appointment.BookedEmail ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
    }
}
